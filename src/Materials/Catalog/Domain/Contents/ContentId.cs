using Materials.Catalog.Domain.ContentVersions;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.Contents;

/// <summary>Identyfikator materiału.</summary>
public readonly record struct ContentId(Guid Value) : IStronglyTypedId
{
    public static ContentId New() => new(Guid.CreateVersion7());

    public static ContentId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
