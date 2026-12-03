using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Terms;

public sealed class Term : AggregateRoot<TermId>
{
    public const int NameMaxLength = 300;

    private Term()
    {
        Name = string.Empty;
        Definition = string.Empty;
    }

    private Term(TermId id, DictionaryCode code, LanguageCode language)
        : base(id)
    {
        Code = code;
        Language = language;
        Name = string.Empty;
        Definition = string.Empty;
    }

    public DictionaryCode Code { get; private set; }

    public LanguageCode Language { get; private set; }

    public string Name { get; private set; }

    public string Definition { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public bool IsDeleted { get; private set; }

    public static Result<Term> Create(DictionaryCode code, LanguageCode language, string? name, string? definition, DateTimeOffset now)
    {
        var term = new Term(TermId.New(), code, language);
        if (term.Revise(name, definition, now).TryGetFailure(out var failure)) return failure;
        return term;
    }

    public Result Revise(string? name, string? definition, DateTimeOffset now)
    {
        List<ValidationError> errors = [.. FieldRules.Required("name", name, NameMaxLength), .. FieldRules.Required("definition", definition)];
        if (errors.Count > 0 || name is null || definition is null) return Failure.Validation(errors);
        Name = name;
        Definition = definition;
        IsDeleted = false;
        UpdatedAt = now;
        return Result.Success();
    }

    public Result Delete(bool usedByPublishedVersion, DateTimeOffset now)
    {
        if (usedByPublishedVersion) return TermErrors.InUse(Code, Language);
        IsDeleted = true;
        UpdatedAt = now;
        return Result.Success();
    }
}
