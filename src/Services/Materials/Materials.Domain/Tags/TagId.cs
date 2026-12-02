using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Tags;

/// <summary>Identyfikator tagu.</summary>
public readonly record struct TagId(Guid Value) : IStronglyTypedId
{
    public static TagId New() => new(Guid.CreateVersion7());

    public static TagId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
