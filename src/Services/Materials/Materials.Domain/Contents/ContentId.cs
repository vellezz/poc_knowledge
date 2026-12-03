using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;

namespace Materials.Domain.Contents;

public readonly record struct ContentId(Guid Value) : IStronglyTypedId<ContentId>
{
    public static ContentId New() => new(Guid.CreateVersion7());

    public static ContentId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
