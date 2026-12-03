using CoachDili.Domain.Abstractions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CoachDili.Infrastructure.Persistence.Conventions;

internal sealed class StronglyTypedIdConverter<TId>() : ValueConverter<TId, Guid>(id => id.Value, value => FromGuid(value))
    where TId : struct, IStronglyTypedId<TId>
{
    // Expression trees cannot call static abstract interface members directly.
    private static TId FromGuid(Guid value) => TId.From(value);
}
