using Materials.Domain.BuildingBlocks;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Infrastructure.Persistence.Conversion;

public sealed class StronglyTypedIdConverter<TId>() : ValueConverter<TId, Guid>(id => id.Value, value => From(value))
    where TId : struct, IStronglyTypedId<TId>
{
    // An expression tree cannot call a static abstract member directly.
    private static TId From(Guid value) => TId.From(value);
}
