namespace CoachDili.Infrastructure.Persistence.Seeding;

/// <summary>Initial trainer account (docs/auth.md §5). The password is a secret: user-secrets locally, env vars in production.</summary>
public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    public string? TrainerEmail { get; set; }

    public string? TrainerPassword { get; set; }
}
