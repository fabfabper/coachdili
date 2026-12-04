namespace CoachDili.Application.Abstractions.Identity;

public static class Roles
{
    public const string Trainer = "Trainer";
    public const string Client = "Client";

    public static IReadOnlyList<string> All { get; } = [Trainer, Client];
}
