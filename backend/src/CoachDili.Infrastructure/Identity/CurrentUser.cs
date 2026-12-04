using System.Security.Claims;
using CoachDili.Application.Abstractions.Identity;
using Microsoft.AspNetCore.Http;

namespace CoachDili.Infrastructure.Identity;

internal sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal =>
        httpContextAccessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user : null;

    public Guid? UserId => ParseGuid(ClaimTypes.NameIdentifier);

    public bool IsTrainer => Principal?.IsInRole(Roles.Trainer) ?? false;

    public Guid? ClientId => ParseGuid(CoachDiliClaimTypes.ClientId);

    private Guid? ParseGuid(string claimType) =>
        Guid.TryParse(Principal?.FindFirstValue(claimType), out var value) ? value : null;
}
