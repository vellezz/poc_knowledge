using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Terms;

/// <summary>Identyfikator pojęcia.</summary>
public readonly record struct TermId(Guid Value) : IStronglyTypedId
{
    public static TermId New() => new(Guid.CreateVersion7());

    public static TermId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
