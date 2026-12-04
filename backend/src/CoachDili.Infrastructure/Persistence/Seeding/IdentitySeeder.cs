using CoachDili.Application.Abstractions.Identity;
using CoachDili.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoachDili.Infrastructure.Persistence.Seeding;

/// <summary>Idempotently ensures the roles and the trainer account exist. An existing trainer is never changed.</summary>
internal sealed partial class IdentitySeeder(
    RoleManager<ApplicationRole> roleManager,
    UserManager<ApplicationUser> userManager,
    IOptions<SeedOptions> options,
    ILogger<IdentitySeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        foreach (var role in Roles.All)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!await roleManager.RoleExistsAsync(role))
            {
                EnsureSucceeded(await roleManager.CreateAsync(new ApplicationRole { Name = role }), "create role");
            }
        }

        await SeedTrainerAsync(cancellationToken);
    }

    private async Task SeedTrainerAsync(CancellationToken cancellationToken)
    {
        var (email, password) = (options.Value.TrainerEmail, options.Value.TrainerPassword);
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            LogTrainerNotConfigured(logger);
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return;
        }

        var trainer = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        EnsureSucceeded(await userManager.CreateAsync(trainer, password), "create the trainer");
        EnsureSucceeded(await userManager.AddToRoleAsync(trainer, Roles.Trainer), "add the trainer role");
        LogTrainerCreated(logger, trainer.Id);
    }

    // Only error codes: descriptions may contain the email address.
    private static void EnsureSucceeded(IdentityResult result, string action)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Identity seeding failed to {action}: {string.Join(", ", result.Errors.Select(e => e.Code))}.");
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Seed:TrainerEmail/Seed:TrainerPassword not configured; no trainer account is seeded.")]
    private static partial void LogTrainerNotConfigured(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded trainer account {UserId}.")]
    private static partial void LogTrainerCreated(ILogger logger, Guid userId);
}
