using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Progress;

public readonly record struct ContentProgressId(Guid Value) : IStronglyTypedId<ContentProgressId>
{
    public static ContentProgressId New() => new(Guid.CreateVersion7());

    public static ContentProgressId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
