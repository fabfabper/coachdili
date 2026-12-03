using CoachDili.Domain.Abstractions;

namespace CoachDili.Api.Infrastructure;

/// <summary>HTTP-level errors that do not originate from a handler.</summary>
public static class ApiErrors
{
    public static readonly Error AntiforgeryTokenInvalid = Error.Validation(
        "Common.AntiforgeryTokenInvalid",
        "The request is missing a valid X-XSRF-TOKEN header.");

    public const string RateLimitedCode = "Common.RateLimited";
}
