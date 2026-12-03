namespace CoachDili.Domain.Abstractions;

/// <summary>
/// Implemented by every entity ID, e.g.
/// <code>
/// public readonly record struct ClientId(Guid Value) : IStronglyTypedId&lt;ClientId&gt;
/// {
///     public static ClientId New() => new(Guid.CreateVersion7());
///     public static ClientId From(Guid value) => new(value);
/// }
/// </code>
/// </summary>
public interface IStronglyTypedId<TSelf>
    where TSelf : struct, IStronglyTypedId<TSelf>
{
    Guid Value { get; }

    static abstract TSelf New();

    static abstract TSelf From(Guid value);
}
