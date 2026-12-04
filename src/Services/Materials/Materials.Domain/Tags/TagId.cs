using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Tags;

public readonly record struct TagId(Guid Value) : IStronglyTypedId<TagId>, IComparable<TagId>
{
    public static TagId New() => new(Guid.CreateVersion7());

    public static TagId From(Guid value) => new(value);

    public int CompareTo(TagId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString();
}
