namespace CoachDili.Domain.Abstractions;

public abstract class Entity<TId>
    where TId : struct, IStronglyTypedId<TId>
{
    protected Entity(TId id)
    {
        Id = id;
    }

    // Required by EF Core.
    protected Entity()
    {
    }

    public TId Id { get; private init; }
}
