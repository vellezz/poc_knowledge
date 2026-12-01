using Materials.Catalog.Domain.Contents;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.ContentVersions;

/// <summary>Identyfikator wersji materiału.</summary>
public readonly record struct ContentVersionId(Guid Value) : IStronglyTypedId
{
    public static ContentVersionId New() => new(Guid.CreateVersion7());

    public static ContentVersionId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
