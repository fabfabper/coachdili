using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Application.Abstractions.Paging;
using CoachDili.Application.Scheduling;
using CoachDili.Domain.Scheduling;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Scheduling;

public sealed class TimeOffEndpointsTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private const string _timeOff = "/api/trainer/time-off";

    // Whole seconds: PostgreSQL stores microseconds, so sub-microsecond ticks would not round-trip.
    private static readonly DateTimeOffset _now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

    [Fact]
    public async Task Create_ValidRequest_Returns201AndTheTimeOffIsListedInUtc()
    {
        var trainer = await SignInAsTrainerAsync();
        var start = new DateTimeOffset(_now.AddDays(10).Date, TimeSpan.FromHours(2));

        var response = await trainer.Http.PostAsJsonAsync(
            _timeOff, new { start, end = start.AddDays(7), reason = "  Holidays " }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
        response.Headers.Location.ShouldBe(new Uri($"{_timeOff}/{id}", UriKind.Relative));

        var item = (await ListAsync(trainer, string.Empty)).Items.ShouldHaveSingleItem();
        item.ShouldBe(new TimeOffDto(id, start, start.AddDays(7), "Holidays"));
        item.Start.Offset.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public async Task Create_InvalidFields_Returns400WithAnErrorPerField()
    {
        var trainer = await SignInAsTrainerAsync();

        var response = await trainer.Http.PostAsJsonAsync(
            _timeOff, new { start = _now, end = _now, reason = new string('x', TimeOff.ReasonMaxLength + 1) }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await ReadJsonAsync(response)).GetProperty("errors");
        Codes(errors, "end").ShouldBe([TimeOffErrors.EndNotAfterStart]);
        Codes(errors, "reason").ShouldBe([TimeOffErrors.ReasonTooLong]);
    }

    [Fact]
    public async Task List_ByDefault_ReturnsOnlyTimeOffThatHasNotEndedOrderedByStart()
    {
        var trainer = await SignInAsTrainerAsync();
        var past = await CreateAsync(trainer, _now.AddDays(-3), _now.AddDays(-2));
        var running = await CreateAsync(trainer, _now.AddHours(-1), _now.AddHours(1));
        var later = await CreateAsync(trainer, _now.AddDays(5), _now.AddDays(6));
        var soon = await CreateAsync(trainer, _now.AddDays(1), _now.AddDays(2));

        var upcoming = await ListAsync(trainer, string.Empty);
        var all = await ListAsync(trainer, "?includePast=true");

        upcoming.Items.Select(t => t.Id).ShouldBe([running, soon, later]);
        upcoming.TotalCount.ShouldBe(3);
        all.Items.Select(t => t.Id).ShouldBe([past, running, soon, later]);
    }

    [Fact]
    public async Task List_InvalidPaging_Returns400()
    {
        var trainer = await SignInAsTrainerAsync();

        var response = await trainer.Http.GetAsync($"{_timeOff}?page=0&pageSize=101", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await ReadJsonAsync(response)).GetProperty("errors");
        Codes(errors, "page").ShouldBe([Paging.PageInvalid]);
        Codes(errors, "pageSize").ShouldBe([Paging.PageSizeInvalid]);
    }

    [Fact]
    public async Task Update_ValidRequest_Returns204AndReplacesTheValues()
    {
        var trainer = await SignInAsTrainerAsync();
        var id = await CreateAsync(trainer, _now.AddDays(1), _now.AddDays(2), "Course");

        var response = await trainer.Http.PutAsJsonAsync(
            $"{_timeOff}/{id}", new { start = _now.AddDays(3), end = _now.AddDays(4), reason = (string?)null }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ListAsync(trainer, string.Empty)).Items.ShouldHaveSingleItem()
            .ShouldBe(new TimeOffDto(id, _now.AddDays(3), _now.AddDays(4), null));
    }

    [Fact]
    public async Task Update_EndBeforeStart_Returns400()
    {
        var trainer = await SignInAsTrainerAsync();
        var id = await CreateAsync(trainer, _now.AddDays(1), _now.AddDays(2));

        var response = await trainer.Http.PutAsJsonAsync(
            $"{_timeOff}/{id}", new { start = _now.AddDays(2), end = _now.AddDays(1) }, CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        Codes((await ReadJsonAsync(response)).GetProperty("errors"), "end").ShouldBe([TimeOffErrors.EndNotAfterStart]);
    }

    [Fact]
    public async Task Delete_Existing_Returns204AndRemovesIt()
    {
        var trainer = await SignInAsTrainerAsync();
        var id = await CreateAsync(trainer, _now.AddDays(1), _now.AddDays(2));

        var response = await trainer.Http.DeleteAsync($"{_timeOff}/{id}", CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ListAsync(trainer, "?includePast=true")).Items.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task UpdateOrDelete_Unknown_Returns404(string method)
    {
        var trainer = await SignInAsTrainerAsync();

        var response = await SendAsync(trainer.Http, method, $"/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadJsonAsync(response)).GetProperty("code").GetString().ShouldBe("TimeOff.NotFound");
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "")]
    [InlineData("PUT", "/00000000-0000-0000-0000-000000000001")]
    [InlineData("DELETE", "/00000000-0000-0000-0000-000000000001")]
    public async Task Endpoints_RequireTheTrainerRole(string method, string suffix)
    {
        var anonymous = await SendAsync(CreateHttpsClient(), method, suffix);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var client = await SignInAsClientAsync(Guid.NewGuid());
        var forbidden = await SendAsync(client.Http, method, suffix);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<Guid> CreateAsync(TestUser trainer, DateTimeOffset start, DateTimeOffset end, string? reason = null)
    {
        var response = await trainer.Http.PostAsJsonAsync(_timeOff, new { start, end, reason }, CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<IdResponse>(CancellationToken)).ShouldNotBeNull().Id;
    }

    private static async Task<PagedList<TimeOffDto>> ListAsync(TestUser trainer, string queryString) =>
        (await trainer.Http.GetFromJsonAsync<PagedList<TimeOffDto>>(_timeOff + queryString, CancellationToken)).ShouldNotBeNull();

    private static async Task<HttpResponseMessage> SendAsync(HttpClient http, string method, string suffix)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), _timeOff + suffix)
        {
            Content = method is "POST" or "PUT" ? JsonContent.Create(new { start = _now, end = _now.AddHours(1) }) : null,
        };
        return await http.SendAsync(request, CancellationToken);
    }

    private static string?[] Codes(JsonElement errors, string field) =>
        [.. errors.GetProperty(field).EnumerateArray().Select(e => e.GetString())];

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
}
