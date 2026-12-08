using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Domain.Scheduling;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Scheduling;

public sealed class AvailabilityEndpointsTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private const string _availability = "/api/trainer/availability";

    [Fact]
    public async Task Get_Initially_ReturnsNoRulesAndAVersion()
    {
        var trainer = await SignInAsTrainerAsync();

        var availability = await GetAsync(trainer);

        availability.GetProperty("version").GetUInt32().ShouldBeGreaterThan(0u);
        availability.GetProperty("rules").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task Put_ValidRules_SavesThemSortedAndReturnsTheNewVersion()
    {
        var trainer = await SignInAsTrainerAsync();
        var version = (await GetAsync(trainer)).GetProperty("version").GetUInt32();

        var response = await trainer.Http.PutAsJsonAsync(
            _availability,
            new
            {
                version,
                rules = new[] { Rule("Saturday", "09:00", "12:00"), Rule("Monday", "14:00", "18:30"), Rule("Monday", "08:00", "12:00") },
            },
            CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var saved = await ReadJsonAsync(response);
        saved.GetProperty("version").GetUInt32().ShouldNotBe(version);
        Rules(saved).ShouldBe(["Monday 08:00-12:00", "Monday 14:00-18:30", "Saturday 09:00-12:00"]);
        Rules(await GetAsync(trainer)).ShouldBe(Rules(saved));
    }

    [Fact]
    public async Task Put_EmptyRules_RemovesAllRules()
    {
        var trainer = await SignInAsTrainerAsync();
        var saved = await PutAsync(trainer, (await GetAsync(trainer)).GetProperty("version").GetUInt32(), Rule("Monday", "08:00", "12:00"));

        var response = await trainer.Http.PutAsJsonAsync(
            _availability, new { version = saved.GetProperty("version").GetUInt32(), rules = Array.Empty<object>() }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        Rules(await GetAsync(trainer)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Put_OverlappingAndInvalidRules_Returns400WithAnErrorPerRule()
    {
        var trainer = await SignInAsTrainerAsync();
        var version = (await GetAsync(trainer)).GetProperty("version").GetUInt32();

        var response = await trainer.Http.PutAsJsonAsync(
            _availability,
            new
            {
                version,
                rules = new[] { Rule("Monday", "08:00", "12:00"), Rule("Monday", "11:00", "13:00"), Rule("Tuesday", "12:00", "08:00") },
            },
            CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await ReadJsonAsync(response)).GetProperty("errors");
        Codes(errors, "rules[1].startTime").ShouldBe([AvailabilityErrors.Overlap]);
        Codes(errors, "rules[2].endTime").ShouldBe([AvailabilityErrors.EndNotAfterStart]);
        errors.EnumerateObject().Count().ShouldBe(2);
    }

    [Theory]
    [InlineData("08:00:30")]
    [InlineData("8 o'clock")]
    public async Task Put_TimeNotInHourMinuteFormat_Returns400(string time)
    {
        var trainer = await SignInAsTrainerAsync();
        var version = (await GetAsync(trainer)).GetProperty("version").GetUInt32();

        var response = await trainer.Http.PutAsJsonAsync(
            _availability, new { version, rules = new[] { Rule("Monday", time, "12:00") } }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Rules(await GetAsync(trainer)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Put_StaleVersion_Returns409AndKeepsTheSavedRules()
    {
        var trainer = await SignInAsTrainerAsync();
        var original = (await GetAsync(trainer)).GetProperty("version").GetUInt32();
        await PutAsync(trainer, original, Rule("Monday", "08:00", "12:00"));

        var response = await trainer.Http.PutAsJsonAsync(
            _availability, new { version = original, rules = new[] { Rule("Friday", "08:00", "12:00") } }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadJsonAsync(response)).GetProperty("code").GetString().ShouldBe("Common.ConcurrencyConflict");
        Rules(await GetAsync(trainer)).ShouldBe(["Monday 08:00-12:00"]);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("PUT")]
    public async Task Endpoints_RequireTheTrainerRole(string method)
    {
        var anonymous = await SendAsync(CreateHttpsClient(), method);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var client = await SignInAsClientAsync(Guid.NewGuid());
        var forbidden = await SendAsync(client.Http, method);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static object Rule(string dayOfWeek, string startTime, string endTime) => new { dayOfWeek, startTime, endTime };

    private static string[] Rules(JsonElement availability) =>
        [.. availability.GetProperty("rules").EnumerateArray().Select(r =>
            $"{r.GetProperty("dayOfWeek").GetString()} {r.GetProperty("startTime").GetString()}-{r.GetProperty("endTime").GetString()}")];

    private static async Task<JsonElement> GetAsync(TestUser trainer) =>
        await trainer.Http.GetFromJsonAsync<JsonElement>(_availability, CancellationToken);

    private static async Task<JsonElement> PutAsync(TestUser trainer, uint version, params object[] rules)
    {
        var response = await trainer.Http.PutAsJsonAsync(_availability, new { version, rules }, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await ReadJsonAsync(response);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient http, string method)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), _availability)
        {
            Content = method == "PUT" ? JsonContent.Create(new { version = 1, rules = Array.Empty<object>() }) : null,
        };
        return await http.SendAsync(request, CancellationToken);
    }

    private static string?[] Codes(JsonElement errors, string field) =>
        [.. errors.GetProperty(field).EnumerateArray().Select(e => e.GetString())];

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
}
