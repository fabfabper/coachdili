namespace CoachDili.Api.Infrastructure;

/// <summary>Endpoint authorization policies (docs/auth.md §6).</summary>
public static class Policies
{
    public const string Trainer = "Trainer";
    public const string Client = "Client";
    public const string Authenticated = "Authenticated";
}
