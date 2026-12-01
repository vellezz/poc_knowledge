using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.Languages;

/// <summary>Identyfikator wpisu słownika języków.</summary>
public readonly record struct LanguageId(Guid Value) : IStronglyTypedId
{
    public static LanguageId New() => new(Guid.CreateVersion7());

    public static LanguageId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
