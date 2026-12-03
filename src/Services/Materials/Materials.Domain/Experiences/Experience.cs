using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Experiences;

public sealed class Experience : AggregateRoot<ExperienceId>
{
    public const int NameMaxLength = 200;

    private Experience()
    {
        Name = string.Empty;
    }

    private Experience(ExperienceId id, ExperienceCode code)
        : base(id)
    {
        Code = code;
        Name = string.Empty;
    }

    public ExperienceCode Code { get; private set; }

    public string Name { get; private set; }

    public static Result<Experience> Create(ExperienceCode code, string? name)
    {
        var experience = new Experience(ExperienceId.New(), code);
        if (experience.Rename(name).TryGetFailure(out var failure)) return failure;
        return experience;
    }

    public Result Rename(string? name)
    {
        List<ValidationError> errors = [.. FieldRules.Required("name", name, NameMaxLength)];
        if (errors.Count > 0 || name is null) return Failure.Validation(errors);
        Name = name;
        return Result.Success();
    }
}
