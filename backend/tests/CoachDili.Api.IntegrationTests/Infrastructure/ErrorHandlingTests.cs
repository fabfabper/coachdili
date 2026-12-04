using System.Net;
using System.Text.Json;
using CoachDili.Api.Infrastructure;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Domain.Abstractions;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Infrastructure;

public sealed class ErrorHandlingTests(ApiFactory factory)
{
    private const string _problemJson = "application/problem+json";

    private readonly HttpClient _client = factory.CreateClient();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(ErrorType.Validation, HttpStatusCode.BadRequest)]
    [InlineData(ErrorType.Unauthorized, HttpStatusCode.Unauthorized)]
    [InlineData(ErrorType.Locked, HttpStatusCode.Locked)]
    [InlineData(ErrorType.Forbidden, HttpStatusCode.Forbidden)]
    [InlineData(ErrorType.NotFound, HttpStatusCode.NotFound)]
    [InlineData(ErrorType.Conflict, HttpStatusCode.Conflict)]
    [InlineData(ErrorType.Problem, HttpStatusCode.UnprocessableEntity)]
    [InlineData(ErrorType.Unavailable, HttpStatusCode.ServiceUnavailable)]
    [InlineData(ErrorType.Failure, HttpStatusCode.InternalServerError)]
    public async Task ToProblem_ErrorType_MapsToStatusWithCodeAndTraceId(ErrorType type, HttpStatusCode expectedStatus)
    {
        var response = await _client.GetAsync($"/test/errors/{type}", _ct);

        response.StatusCode.ShouldBe(expectedStatus);
        response.Content.Headers.ContentType?.MediaType.ShouldBe(_problemJson);
        var problem = await ReadJsonAsync(response);
        problem.GetProperty("status").GetInt32().ShouldBe((int)expectedStatus);
        problem.GetProperty("code").GetString().ShouldBe("Test.Reason");
        problem.GetProperty("detail").GetString().ShouldBe("Test description.");
        problem.GetProperty("traceId").GetString().ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task ToProblem_ValidationError_Returns400WithErrorsDictionary()
    {
        var response = await _client.GetAsync("/test/validation", _ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await ReadJsonAsync(response);
        problem.GetProperty("code").GetString().ShouldBe("Common.ValidationFailed");
        problem.GetProperty("errors").GetProperty("firstName")[0].GetString().ShouldBe("Clients.FirstNameRequired");
    }

    [Fact]
    public async Task UnhandledException_Returns500ProblemWithoutInternalDetails()
    {
        var response = await _client.GetAsync("/test/throw", _ct);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentType?.MediaType.ShouldBe(_problemJson);
        var body = await response.Content.ReadAsStringAsync(_ct);
        body.ShouldNotContain(TestEndpoints.ExceptionMessage);
        var problem = JsonDocument.Parse(body).RootElement;
        problem.GetProperty("code").GetString().ShouldBe("Common.Unexpected");
        problem.GetProperty("traceId").GetString().ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task UnknownRoute_Returns404Problem()
    {
        var response = await _client.GetAsync("/does-not-exist", _ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe(_problemJson);
    }

    [Fact]
    public void ToProblem_SuccessfulResult_Throws()
    {
        Should.Throw<InvalidOperationException>(() => Result.Success().ToProblem());
    }

    private async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(_ct)).RootElement;
}
