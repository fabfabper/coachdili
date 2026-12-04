using CoachDili.Application.Abstractions.Identity;
using Microsoft.AspNetCore.Identity;

namespace CoachDili.Infrastructure.Identity;

internal sealed class IdentityService(UserManager<ApplicationUser> userManager) : IIdentityService
{
    public async Task<UserAccount?> GetUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return null;
        }

        var roles = await userManager.GetRolesAsync(user);
        return new UserAccount(user.Id, user.Email ?? string.Empty, [.. roles.Order(StringComparer.Ordinal)]);
    }
}
