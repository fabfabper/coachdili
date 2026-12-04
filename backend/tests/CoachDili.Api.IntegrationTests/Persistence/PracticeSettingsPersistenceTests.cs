using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Domain.Settings;
using CoachDili.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Persistence;

public sealed class PracticeSettingsPersistenceTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task SaveChanges_RowChangedSinceLoading_ThrowsConcurrencyException()
    {
        await using var first = Factory.Services.CreateAsyncScope();
        await using var second = Factory.Services.CreateAsyncScope();
        var firstDb = first.ServiceProvider.GetRequiredService<AppDbContext>();
        var secondDb = second.ServiceProvider.GetRequiredService<AppDbContext>();
        var loadedFirst = await firstDb.PracticeSettings.SingleAsync(CancellationToken);
        var loadedSecond = await secondDb.PracticeSettings.SingleAsync(CancellationToken);

        Update(loadedSecond, "Second");
        await secondDb.SaveChangesAsync(CancellationToken);
        Update(loadedFirst, "First");

        await Should.ThrowAsync<DbUpdateConcurrencyException>(firstDb.SaveChangesAsync(CancellationToken));
    }

    [Fact]
    public async Task SaveChanges_PersistsAllGroupsAndAuditFields()
    {
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Update(await db.PracticeSettings.SingleAsync(CancellationToken), "Saved");
            await db.SaveChangesAsync(CancellationToken);
        }

        await using var verify = Factory.Services.CreateAsyncScope();
        var settings = await verify.ServiceProvider.GetRequiredService<AppDbContext>().PracticeSettings.AsNoTracking().SingleAsync(CancellationToken);
        settings.Practice.Name.ShouldBe("Saved");
        settings.Practice.DefaultLanguage.ShouldBe(Domain.Common.Language.En);
        settings.Scheduling.BufferMinutes.ShouldBe(20);
        settings.Notifications.ReminderHoursBefore.ShouldBe(12);
        settings.ModifiedAt.ShouldNotBeNull();
    }

    private static void Update(PracticeSettings settings, string name) =>
        settings.Update(
            PracticeInfo.Create(name, null, "Europe/Zurich", "CHF", "en").Value,
            SchedulingSettings.Create(24, 24, 56, 20, 30, 4, true).Value,
            PaymentSettings.Create(true, 30).Value,
            NotificationSettings.Create(true, 12).Value,
            currencyInUse: false).IsSuccess.ShouldBeTrue();
}
