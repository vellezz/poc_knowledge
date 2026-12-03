using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Languages;

public sealed class Language : AggregateRoot<LanguageId>
{
    public const int NameMaxLength = 100;

    private Language()
    {
        Name = string.Empty;
    }

    private Language(LanguageId id, LanguageCode code)
        : base(id)
    {
        Code = code;
        Name = string.Empty;
    }

    public LanguageCode Code { get; private set; }

    public string Name { get; private set; }

    public Collation Collation { get; private set; }

    public static Result<Language> Create(LanguageCode code, string? name, Collation collation)
    {
        var language = new Language(LanguageId.New(), code);
        if (language.Describe(name, collation).TryGetFailure(out var failure)) return failure;
        return language;
    }

    public Result Describe(string? name, Collation collation)
    {
        List<ValidationError> errors = [.. FieldRules.Required("name", name, NameMaxLength)];
        if (errors.Count > 0 || name is null) return Failure.Validation(errors);
        Name = name;
        Collation = collation;
        return Result.Success();
    }
}
