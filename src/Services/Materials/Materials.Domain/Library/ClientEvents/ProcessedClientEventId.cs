using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.ClientEvents;

public readonly record struct ProcessedClientEventId(Guid Value) : IStronglyTypedId<ProcessedClientEventId>
{
    public static ProcessedClientEventId New() => new(Guid.CreateVersion7());

    public static ProcessedClientEventId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
