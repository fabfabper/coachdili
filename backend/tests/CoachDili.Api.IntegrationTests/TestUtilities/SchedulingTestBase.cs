using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Application.Settings.GetPracticeSettings;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Common;
using CoachDili.Domain.Packages;
using CoachDili.Infrastructure.Email;
using CoachDili.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.TestUtilities;

/// <summary>Practice setup and seeding for scheduling tests (practice time zone Europe/Zurich).</summary>
public abstract class SchedulingTestBase(ApiFactory factory) : IntegrationTestBase(factory)
{
    protected static readonly TimeZoneInfo Zurich = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    protected static DateOnly Today() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Zurich).DateTime);

    /// <summary>The instant of a wall-clock time in the practice time zone.</summary>
    protected static DateTimeOffset Local(DateOnly date, string time)
    {
        var local = date.ToDateTime(TimeOnly.Parse(time, CultureInfo.InvariantCulture));
        return new DateTimeOffset(local, Zurich.GetUtcOffset(local));
    }

    protected static string LocalTime(DateTimeOffset instant) =>
        TimeZoneInfo.ConvertTime(instant, Zurich).ToString("HH:mm", CultureInfo.InvariantCulture);

    protected static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken)).GetProperty("code").GetString();

    /// <summary>
    /// Settings from <see cref="PracticeSettingsRequestBuilder"/> (lead time 6 h, horizon 60 days, buffer 10 min,
    /// 30-minute grid, contact email info@dili.test, language de) and availability 08:00–12:00 every day.
    /// Returns the signed-in trainer.
    /// </summary>
    protected async Task<TestUser> SetUpPracticeAsync(
        Func<SchedulingSettingsDto, SchedulingSettingsDto>? scheduling = null,
        bool notifyTrainer = true)
    {
        var trainer = await SignInAsTrainerAsync();
        var settings = await trainer.Http.GetFromJsonAsync<PracticeSettingsDetailsDto>("/api/trainer/settings", CancellationToken);
        var request = new PracticeSettingsRequestBuilder()
            .WithScheduling(scheduling ?? (s => s))
            .WithNotifications(n => n with { NotifyTrainerOnClientBooking = notifyTrainer })
            .Build(settings!.Version);
        (await trainer.Http.PutAsJsonAsync("/api/trainer/settings", request, CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var availability = await trainer.Http.GetFromJsonAsync<JsonElement>("/api/trainer/availability", CancellationToken);
        var rules = Enum.GetNames<DayOfWeek>().Select(day => new { dayOfWeek = day, startTime = "08:00", endTime = "12:00" });
        var saved = await trainer.Http.PutAsJsonAsync(
            "/api/trainer/availability", new { version = availability.GetProperty("version").GetUInt32(), rules }, CancellationToken);
        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        return trainer;
    }

    /// <summary>An active client with a 10-session package sold today, valid from a week ago (+ <paramref name="validityDays"/>).</summary>
    protected async Task<(Client Client, ClientPackage Package)> SeedClientWithPackageAsync(int? validityDays = null, int durationMinutes = 60)
    {
        var client = Client.Create("Anna", "Muster", $"anna-{Guid.NewGuid():N}@example.com", null, null, Language.De, null, Today()).Value;
        var product = Package.Create(PackageKind.Package, $"Abo {Guid.NewGuid():N}", null, 10, durationMinutes, 1000m, "CHF", validityDays, false, 0).Value;
        var clientPackage = ClientPackage.SellByTrainer(client, product, null, Today().AddDays(-7), DateTimeOffset.UtcNow, Today()).Value;
        await SaveAsync(db =>
        {
            db.Clients.Add(client);
            db.Packages.Add(product);
            db.ClientPackages.Add(clientPackage);
        });
        return (client, clientPackage);
    }

    protected Task SaveAsync(Action<AppDbContext> change) => SaveAsync(db =>
    {
        change(db);
        return Task.CompletedTask;
    });

    protected async Task SaveAsync(Func<AppDbContext, Task> change)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await change(db);
        await db.SaveChangesAsync(CancellationToken);
    }

    /// <summary>Emails waiting in the outbox, oldest first.</summary>
    private protected async Task<List<EmailPayload>> QueuedEmailsAsync()
    {
        var payloads = await ReadAsync(db => db.OutboxMessages.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id).Select(m => m.Payload).ToListAsync(CancellationToken));
        return [.. payloads.Select(p => JsonSerializer.Deserialize<EmailPayload>(p)!)];
    }

    protected async Task<T> ReadAsync<T>(Func<AppDbContext, Task<T>> read)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
