using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;

namespace Materials.Domain.Contents;

public readonly record struct ContentId(Guid Value) : IStronglyTypedId<ContentId>, IComparable<ContentId>
{
    public static ContentId New() => new(Guid.CreateVersion7());

    public static ContentId From(Guid value) => new(value);

    public int CompareTo(ContentId other) => Value.CompareTo(other.Value);

    public static explicit operator Guid(ContentId id) => id.Value;

    public override string ToString() => Value.ToString();
}
