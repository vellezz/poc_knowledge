using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Terms;

public readonly record struct TermId(Guid Value) : IStronglyTypedId<TermId>, IComparable<TermId>
{
    public static TermId New() => new(Guid.CreateVersion7());

    public static TermId From(Guid value) => new(value);

    public int CompareTo(TermId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString();
}
