using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Languages;

public readonly record struct LanguageId(Guid Value) : IStronglyTypedId<LanguageId>
{
    public static LanguageId New() => new(Guid.CreateVersion7());

    public static LanguageId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
