namespace CoachDili.Application.Abstractions.Data;

/// <summary>
/// A database constraint that backs a business rule rejected a save (e.g. two bookings raced for one slot).
/// <see cref="Messaging.Decorators.TransactionDecorator"/> turns known constraints into errors.
/// </summary>
public sealed class ConstraintViolationException(string constraintName, Exception innerException)
    : Exception($"The constraint '{constraintName}' was violated.", innerException)
{
    public string ConstraintName { get; } = constraintName;
}
