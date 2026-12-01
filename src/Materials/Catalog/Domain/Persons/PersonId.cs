using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.Persons;

/// <summary>Identyfikator osoby.</summary>
public readonly record struct PersonId(Guid Value) : IStronglyTypedId
{
    public static PersonId New() => new(Guid.CreateVersion7());

    public static PersonId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
