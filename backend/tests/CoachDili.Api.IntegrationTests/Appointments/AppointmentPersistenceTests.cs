using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Appointments;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using CoachDili.Domain.Packages;
using CoachDili.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Appointments;

public sealed class AppointmentPersistenceTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private static readonly TimeSpan _buffer = TimeSpan.FromMinutes(15);

    // Whole seconds: PostgreSQL stores microseconds, so sub-microsecond ticks would not round-trip.
    private readonly DateTimeOffset _now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

    private DateTimeOffset Start => _now.AddDays(3);

    [Fact]
    public async Task SaveChanges_RoundTripsAllFields()
    {
        var (client, package) = await SeedClientWithPackageAsync();
        var appointment = Appointment.Schedule(client, Start, 60, package, Today(Start), AppointmentParty.Client, "Studio", _now).Value;
        appointment.Cancel(AppointmentParty.Client, "Sick", _now, TimeSpan.FromHours(24), package);
        await SaveAsync(db =>
        {
            db.ClientPackages.Update(package);
            db.Appointments.Add(appointment);
        });

        var loaded = await ReadAsync(db => db.Appointments.AsNoTracking().SingleAsync(a => a.Id == appointment.Id, CancellationToken));

        loaded.ClientId.ShouldBe(client.Id);
        loaded.ClientPackageId.ShouldBe(package.Id);
        (loaded.Start, loaded.End).ShouldBe((Start, Start.AddMinutes(60)));
        loaded.Status.ShouldBe(AppointmentStatus.Cancelled);
        loaded.BookedBy.ShouldBe(AppointmentParty.Client);
        loaded.CancelledBy.ShouldBe(AppointmentParty.Client);
        loaded.CancelledAt.ShouldBe(_now);
        loaded.CancellationReason.ShouldBe("Sick");
        loaded.Location.ShouldBe("Studio");
        loaded.Version.ShouldBeGreaterThan(0u);
    }

    [Fact]
    public async Task SaveChanges_OverlappingBlockingAppointments_ViolateTheExclusionConstraint()
    {
        var (client, _) = await SeedClientWithPackageAsync();
        await SaveAsync(db => db.Appointments.Add(Uncovered(client, Start)));
        var hold = Appointment.HoldForPayment(client, Start.AddMinutes(30), 60, _now, TimeSpan.FromMinutes(30)).Value;

        var exception = await Should.ThrowAsync<ConstraintViolationException>(SaveAsync(db => db.Appointments.Add(hold)));

        exception.ConstraintName.ShouldBe(AppointmentErrors.NoOverlapConstraint);
    }

    [Fact]
    public async Task SaveChanges_BackToBackOrOverlappingACancelledAppointment_IsAllowed()
    {
        var (client, _) = await SeedClientWithPackageAsync();
        var cancelled = Uncovered(client, Start);
        cancelled.Cancel(AppointmentParty.Trainer, null, _now, TimeSpan.Zero, null);
        await SaveAsync(db => db.Appointments.Add(cancelled));

        await SaveAsync(db =>
        {
            db.Appointments.Add(Uncovered(client, Start));
            db.Appointments.Add(Uncovered(client, Start.AddMinutes(60)));
        });

        (await ReadAsync(db => db.Appointments.CountAsync(CancellationToken))).ShouldBe(3);
    }

    [Fact]
    public async Task CheckSlot_ExpiredHold_IsEndedSoTheSlotCanBeBookedInTheSameSave()
    {
        var (client, _) = await SeedClientWithPackageAsync();
        var hold = Appointment.HoldForPayment(client, Start, 60, _now.AddHours(-1), TimeSpan.FromMinutes(30)).Value;
        await SaveAsync(db => db.Appointments.Add(hold));
        var booking = Uncovered(client, Start);

        await SaveAsync(async db =>
        {
            (await db.CheckSlotAsync(Start, Start.AddMinutes(60), _buffer, _now, null, CancellationToken)).IsSuccess.ShouldBeTrue();
            db.Appointments.Add(booking);
        });

        var statuses = await ReadAsync(db => db.Appointments.ToDictionaryAsync(a => a.Id, a => a.Status, CancellationToken));
        statuses[hold.Id].ShouldBe(AppointmentStatus.HoldExpired);
        statuses[booking.Id].ShouldBe(AppointmentStatus.Scheduled);
    }

    [Theory]
    [InlineData(30, "Appointments.Overlap")]
    [InlineData(70, "Appointments.BufferConflict")]
    [InlineData(75, null)]
    public async Task CheckSlot_ReportsOverlapsAndBufferConflicts(int minutesAfterStart, string? expectedCode)
    {
        var (client, _) = await SeedClientWithPackageAsync();
        await SaveAsync(db => db.Appointments.Add(Uncovered(client, Start)));
        var start = Start.AddMinutes(minutesAfterStart);

        var result = await ReadAsync(db => db.CheckSlotAsync(start, start.AddMinutes(60), _buffer, _now, null, CancellationToken));

        (result.IsSuccess ? null : result.Error.Code).ShouldBe(expectedCode);
    }

    [Fact]
    public async Task ArchiveClient_CancelsFutureAppointmentsAndReleasesTheirCredits()
    {
        var (client, package) = await SeedClientWithPackageAsync();
        var future = Appointment.Schedule(client, Start, 60, package, Today(Start), AppointmentParty.Trainer, null, _now).Value;
        var past = Appointment.Schedule(client, _now.AddDays(-1), 60, package, Today(_now), AppointmentParty.Trainer, null, _now).Value;
        var hold = Appointment.HoldForPayment(client, Start.AddHours(3), 60, _now, TimeSpan.FromMinutes(30)).Value;
        await SaveAsync(db =>
        {
            db.ClientPackages.Update(package);
            db.Appointments.AddRange(future, past, hold);
        });
        var trainer = await SignInAsTrainerAsync();

        var response = await trainer.Http.PostAsync($"/api/trainer/clients/{client.Id.Value}/archive", null, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var statuses = await ReadAsync(db => db.Appointments.ToDictionaryAsync(a => a.Id, a => a.Status, CancellationToken));
        statuses[future.Id].ShouldBe(AppointmentStatus.Cancelled);
        statuses[past.Id].ShouldBe(AppointmentStatus.Scheduled);
        statuses[hold.Id].ShouldBe(AppointmentStatus.HoldExpired);
        (await ReadAsync(db => db.ClientPackages.SingleAsync(CancellationToken))).UsedCredits.ShouldBe(1);
    }

    [Fact]
    public async Task CancelClientPackage_WithAFutureScheduledAppointment_Returns422()
    {
        var (client, package) = await SeedClientWithPackageAsync();
        var appointment = Appointment.Schedule(client, Start, 60, package, Today(Start), AppointmentParty.Trainer, null, _now).Value;
        await SaveAsync(db =>
        {
            db.ClientPackages.Update(package);
            db.Appointments.Add(appointment);
        });

        var response = await CancelPackageAsync(package);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString()
            .ShouldBe("ClientPackages.HasFutureAppointments");
    }

    [Fact]
    public async Task CancelClientPackage_OnlyPastOrCancelledAppointments_Succeeds()
    {
        var (client, package) = await SeedClientWithPackageAsync();
        var cancelled = Appointment.Schedule(client, Start, 60, package, Today(Start), AppointmentParty.Trainer, null, _now).Value;
        cancelled.Cancel(AppointmentParty.Trainer, null, _now, TimeSpan.Zero, package);
        var past = Appointment.Schedule(client, _now.AddDays(-1), 60, package, Today(_now), AppointmentParty.Trainer, null, _now).Value;
        await SaveAsync(db =>
        {
            db.ClientPackages.Update(package);
            db.Appointments.AddRange(cancelled, past);
        });

        var response = await CancelPackageAsync(package);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static DateOnly Today(DateTimeOffset instant) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich")).DateTime);

    private async Task<HttpResponseMessage> CancelPackageAsync(ClientPackage package)
    {
        var trainer = await SignInAsTrainerAsync();
        var version = await ReadAsync(db => db.ClientPackages.Select(p => p.Version).SingleAsync(CancellationToken));
        return await trainer.Http.PostAsJsonAsync(
            $"/api/trainer/client-packages/{package.Id.Value}/cancel", new { version }, CancellationToken);
    }

    private Appointment Uncovered(Client client, DateTimeOffset start) =>
        Appointment.Schedule(client, start, 60, null, Today(start), AppointmentParty.Trainer, null, _now).Value;

    private async Task<(Client Client, ClientPackage Package)> SeedClientWithPackageAsync()
    {
        var client = Client.Create("Anna", "Muster", $"anna-{Guid.NewGuid():N}@example.com", null, null, Language.De, null, Today(_now)).Value;
        var product = Package.Create(PackageKind.Package, $"Abo {Guid.NewGuid():N}", null, 10, 60, 1000m, "CHF", null, false, 0).Value;
        var package = ClientPackage.SellByTrainer(client, product, null, Today(_now).AddDays(-7), _now, Today(_now)).Value;
        await SaveAsync(db =>
        {
            db.Clients.Add(client);
            db.Packages.Add(product);
            db.ClientPackages.Add(package);
        });
        return (client, package);
    }

    private Task SaveAsync(Action<AppDbContext> change) => SaveAsync(db =>
    {
        change(db);
        return Task.CompletedTask;
    });

    private async Task SaveAsync(Func<AppDbContext, Task> change)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await change(db);
        await db.SaveChangesAsync(CancellationToken);
    }

    private async Task<T> ReadAsync<T>(Func<AppDbContext, Task<T>> read)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
