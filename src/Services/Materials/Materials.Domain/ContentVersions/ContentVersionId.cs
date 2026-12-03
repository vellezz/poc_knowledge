using Materials.Domain.BuildingBlocks;
using Materials.Domain.Contents;

namespace Materials.Domain.ContentVersions;

public readonly record struct ContentVersionId(Guid Value) : IStronglyTypedId<ContentVersionId>, IComparable<ContentVersionId>
{
    public static ContentVersionId New() => new(Guid.CreateVersion7());

    public static ContentVersionId From(Guid value) => new(value);

    public int CompareTo(ContentVersionId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString();
}
