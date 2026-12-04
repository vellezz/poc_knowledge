using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Tags;

public sealed class Tag : AggregateRoot<TagId>
{
    public const int NameMaxLength = 200;

    private Tag()
    {
        Name = string.Empty;
    }

    private Tag(TagId id, DictionaryCode code, LanguageCode language)
        : base(id)
    {
        Code = code;
        Language = language;
        Name = string.Empty;
    }

    public DictionaryCode Code { get; private set; }

    public LanguageCode Language { get; private set; }

    public string Name { get; private set; }

    public static Result<Tag> Create(DictionaryCode code, LanguageCode language, string? name)
    {
        var tag = new Tag(TagId.New(), code, language);
        if (tag.Rename(name).TryGetFailure(out var failure)) return failure;
        return tag;
    }

    public Result Rename(string? name)
    {
        List<ValidationError> errors = [.. FieldRules.Required("name", name, NameMaxLength)];
        if (errors.Count > 0 || name is null) return Failure.Validation(errors);
        Name = name;
        return Result.Success();
    }
}
