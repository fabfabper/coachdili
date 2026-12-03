namespace CoachDili.Domain.Abstractions;

/// <summary>Input validation failed. <see cref="Errors"/> maps camelCase property paths to error codes.</summary>
public sealed record ValidationError : Error
{
    public ValidationError(IReadOnlyDictionary<string, string[]> errors)
        : base("Common.ValidationFailed", "One or more validation errors occurred.", ErrorType.Validation)
    {
        Errors = errors;
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}
