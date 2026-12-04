namespace CoachDili.Application.Abstractions.Settings;

/// <summary>Whether amounts in the practice currency exist, which locks <c>Practice.Currency</c>.</summary>
public interface ICurrencyUsage
{
    /// <summary>True once any product, order or payment exists.</summary>
    Task<bool> IsInUseAsync(CancellationToken cancellationToken);
}
