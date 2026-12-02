using Materials.Domain.ContentVersions;
using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Contents;

/// <summary>Identyfikator materiału.</summary>
public readonly record struct ContentId(Guid Value) : IStronglyTypedId
{
    public static ContentId New() => new(Guid.CreateVersion7());

    public static ContentId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
