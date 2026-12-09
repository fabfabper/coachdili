using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Application.Settings.GetPracticeSettings;
using CoachDili.Application.Settings.GetPublicSettings;
using CoachDili.Infrastructure.Email;
using CoachDili.Infrastructure.Persistence;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Settings;

public sealed class SettingsEndpointsTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private const string _trainerSettings = "/api/trainer/settings";
    private const string _publicSettings = "/api/public/settings";

    [Fact]
    public async Task Get_Trainer_ReturnsTheSeededDefaults()
    {
        var trainer = await SignInAsTrainerAsync();

        var settings = await trainer.Http.GetFromJsonAsync<PracticeSettingsDetailsDto>(_trainerSettings, CancellationToken);

        settings.ShouldNotBeNull();
        settings.Version.ShouldBeGreaterThan(0u);
        settings.CurrencyLocked.ShouldBeFalse();
        // The test host has no Seed:TrainerEmail, so there is no initial contact email.
        settings.Practice.ShouldBe(new PracticeInfoDto("CoachDili", null, "Europe/Zurich", "CHF", "de"));
        settings.Scheduling.ShouldBe(new SchedulingSettingsDto(24, 24, 56, 15, 30, 4, true));
        settings.Payments.ShouldBe(new PaymentSettingsDto(true, 30));
        settings.Notifications.ShouldBe(new NotificationSettingsDto(true, null));
    }

    [Fact]
    public async Task Put_ValidSettings_SavesThemAndReturnsTheNewVersion()
    {
        var trainer = await SignInAsTrainerAsync();
        var current = await GetAsync(trainer);
        var request = new PracticeSettingsRequestBuilder().Build(current.Version);

        var response = await trainer.Http.PutAsJsonAsync(_trainerSettings, request, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var saved = (await response.Content.ReadFromJsonAsync<PracticeSettingsDetailsDto>(CancellationToken)).ShouldNotBeNull();
        saved.Version.ShouldNotBe(current.Version);
        saved.Practice.ShouldBe(request.Practice);
        saved.Scheduling.ShouldBe(request.Scheduling);
        saved.Payments.ShouldBe(request.Payments);
        saved.Notifications.ShouldBe(request.Notifications);
        (await GetAsync(trainer)).ShouldBe(saved);

        var again = await trainer.Http.PutAsJsonAsync(_trainerSettings, request with { Version = saved.Version }, CancellationToken);
        again.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Put_StaleVersion_Returns409AndKeepsTheSavedSettings()
    {
        var trainer = await SignInAsTrainerAsync();
        var original = await GetAsync(trainer);
        await trainer.Http.PutAsJsonAsync(_trainerSettings, new PracticeSettingsRequestBuilder().Build(original.Version), CancellationToken);

        var stale = new PracticeSettingsRequestBuilder().WithPractice(p => p with { Name = "Overwritten" }).Build(original.Version);
        var response = await trainer.Http.PutAsJsonAsync(_trainerSettings, stale, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadJsonAsync(response)).GetProperty("code").GetString().ShouldBe("Common.ConcurrencyConflict");
        (await GetAsync(trainer)).Practice.Name.ShouldBe("Studio Dili");
    }

    [Fact]
    public async Task Put_InvalidValues_Returns400WithAnErrorPerField()
    {
        var trainer = await SignInAsTrainerAsync();
        var current = await GetAsync(trainer);
        var request = new PracticeSettingsRequestBuilder()
            .WithPractice(p => p with { Name = " ", TimeZone = "Mars/Olympus", DefaultLanguage = "fr" })
            .WithScheduling(s => s with { BufferMinutes = 7, SlotGranularityMinutes = 20, MaxBookingHorizonDays = 0 })
            .WithPayments(p => p with { CheckoutTimeoutMinutes = 10 })
            .Build(current.Version);

        var response = await trainer.Http.PutAsJsonAsync(_trainerSettings, request, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await ReadJsonAsync(response)).GetProperty("errors");
        Codes(errors, "practice.name").ShouldBe(["Settings.NameRequired"]);
        Codes(errors, "practice.timeZone").ShouldBe(["Settings.TimeZoneInvalid"]);
        Codes(errors, "practice.defaultLanguage").ShouldBe(["Settings.LanguageInvalid"]);
        Codes(errors, "scheduling.bufferMinutes").ShouldBe(["Settings.BufferNotMultipleOfFive"]);
        Codes(errors, "scheduling.slotGranularityMinutes").ShouldBe(["Settings.SlotGranularityInvalid"]);
        Codes(errors, "scheduling.maxBookingHorizonDays").ShouldBe(["Settings.OutOfRange"]);
        Codes(errors, "payments.checkoutTimeoutMinutes").ShouldBe(["Settings.OutOfRange"]);
        (await GetAsync(trainer)).Version.ShouldBe(current.Version);
    }

    [Fact]
    public async Task Put_MissingGroup_Returns400()
    {
        var trainer = await SignInAsTrainerAsync();
        var current = await GetAsync(trainer);
        var request = new PracticeSettingsRequestBuilder().Build(current.Version) with { Scheduling = null! };

        var response = await trainer.Http.PutAsJsonAsync(_trainerSettings, request, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Codes((await ReadJsonAsync(response)).GetProperty("errors"), "scheduling").ShouldBe(["Common.Required"]);
    }

    [Fact]
    public async Task Put_CurrencyInUse_RejectsACurrencyChangeButAcceptsOtherChanges()
    {
        var currencyUsage = Substitute.For<ICurrencyUsage>();
        currencyUsage.IsInUseAsync(Arg.Any<CancellationToken>()).Returns(true);
        await using var factory = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddScoped(_ => currencyUsage)));
        var trainer = await SignInAsTrainerAsync(factory);
        var current = await GetAsync(trainer);

        var changeCurrency = new PracticeSettingsRequestBuilder().WithPractice(p => p with { Currency = "EUR" }).Build(current.Version);
        var rejected = await trainer.Http.PutAsJsonAsync(_trainerSettings, changeCurrency, CancellationToken);
        var keepCurrency = await trainer.Http.PutAsJsonAsync(
            _trainerSettings, new PracticeSettingsRequestBuilder().Build(current.Version), CancellationToken);

        current.CurrencyLocked.ShouldBeTrue();
        rejected.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Codes((await ReadJsonAsync(rejected)).GetProperty("errors"), "practice.currency").ShouldBe(["Settings.CurrencyLocked"]);
        keepCurrency.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Public_Anonymous_ReturnsOnlyPublicValuesAndReflectsSavedChanges()
    {
        var anonymous = CreateHttpsClient();
        var before = await anonymous.GetFromJsonAsync<PublicSettingsDto>(_publicSettings, CancellationToken);
        var trainer = await SignInAsTrainerAsync();
        var request = new PracticeSettingsRequestBuilder()
            .WithPractice(p => p with { Name = "Studio Neu", DefaultLanguage = "en" })
            .WithScheduling(s => s with { CancellationDeadlineHours = 48 })
            .WithPayments(p => p with { OnlinePaymentsEnabled = false, CheckoutTimeoutMinutes = 45 })
            .Build((await GetAsync(trainer)).Version);
        await trainer.Http.PutAsJsonAsync(_trainerSettings, request, CancellationToken);

        var json = await anonymous.GetStringAsync(_publicSettings, CancellationToken);

        before.ShouldBe(new PublicSettingsDto("CoachDili", "de", "Europe/Zurich", "CHF", true, true, 24, 30));
        JsonSerializer.Deserialize<PublicSettingsDto>(json, JsonSerializerOptions.Web)
            .ShouldBe(new PublicSettingsDto("Studio Neu", "en", "Europe/Zurich", "CHF", false, true, 48, 45));
        json.ShouldNotContain("info@dili.test");
    }

    [Fact]
    public async Task Public_IsServedFromTheCacheUntilSettingsAreSavedThroughTheApplication()
    {
        var anonymous = CreateHttpsClient();
        await anonymous.GetFromJsonAsync<PublicSettingsDto>(_publicSettings, CancellationToken);
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlRawAsync(
                "UPDATE app.practice_settings SET practice_name = 'Changed in SQL'", CancellationToken);
        }

        var cached = await anonymous.GetFromJsonAsync<PublicSettingsDto>(_publicSettings, CancellationToken);

        cached!.PracticeName.ShouldBe("CoachDili");
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("PUT")]
    public async Task TrainerSettings_AnonymousOrClient_Returns401Or403(string method)
    {
        var anonymous = CreateHttpsClient();
        SetAntiforgeryHeader(anonymous, await GetAntiforgeryTokenAsync(anonymous));
        var client = await SignInAsClientAsync(Guid.NewGuid());

        HttpRequestMessage Request() => new(new HttpMethod(method), _trainerSettings)
        {
            Content = method == "PUT" ? JsonContent.Create(new PracticeSettingsRequestBuilder().Build(1)) : null,
        };

        (await anonymous.SendAsync(Request(), CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.Http.SendAsync(Request(), CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ForgotPassword_WithoutLanguage_UsesThePracticeDefaultLanguage()
    {
        var trainer = await SignInAsTrainerAsync();
        var request = new PracticeSettingsRequestBuilder().WithPractice(p => p with { DefaultLanguage = "en" })
            .Build((await GetAsync(trainer)).Version);
        await trainer.Http.PutAsJsonAsync(_trainerSettings, request, CancellationToken);
        await CreateUserAsync("anna@test.local", Roles.Client, "correct horse battery");

        var anonymous = CreateHttpsClient();
        SetAntiforgeryHeader(anonymous, await GetAntiforgeryTokenAsync(anonymous));
        await anonymous.PostAsJsonAsync("/api/auth/password/forgot", new { email = "anna@test.local" }, CancellationToken);

        await using var scope = Factory.Services.CreateAsyncScope();
        var payload = await scope.ServiceProvider.GetRequiredService<AppDbContext>().OutboxMessages
            .Select(m => m.Payload).SingleAsync(CancellationToken);
        JsonSerializer.Deserialize<EmailPayload>(payload)!.Subject.ShouldBe("Reset your password");
    }

    private static async Task<PracticeSettingsDetailsDto> GetAsync(TestUser trainer) =>
        (await trainer.Http.GetFromJsonAsync<PracticeSettingsDetailsDto>(_trainerSettings, CancellationToken)).ShouldNotBeNull();

    private static string?[] Codes(JsonElement errors, string field) =>
        [.. errors.GetProperty(field).EnumerateArray().Select(e => e.GetString())];

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(CancellationToken)).RootElement;
}
