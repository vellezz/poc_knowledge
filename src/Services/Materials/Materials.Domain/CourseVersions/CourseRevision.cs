using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.CourseVersions;

public sealed record CourseRevision
{
    private CourseRevision(
        string title, string? summary, int? durationSec, string? level, string? ageBand, DateOnly? reviewDueAt, bool isMajorChange,
        IReadOnlyList<ExperienceCode> experiences, IReadOnlyList<DictionaryCode> tags, IReadOnlyList<ModulePlan> modules)
    {
        Title = title;
        Summary = summary;
        DurationSec = durationSec;
        Level = level;
        AgeBand = ageBand;
        ReviewDueAt = reviewDueAt;
        IsMajorChange = isMajorChange;
        Experiences = experiences;
        Tags = tags;
        Modules = modules;
    }

    public string Title { get; }

    public string? Summary { get; }

    public int? DurationSec { get; }

    public string? Level { get; }

    public string? AgeBand { get; }

    public DateOnly? ReviewDueAt { get; }

    public bool IsMajorChange { get; }

    public IReadOnlyList<ExperienceCode> Experiences { get; }

    public IReadOnlyList<DictionaryCode> Tags { get; }

    public IReadOnlyList<ModulePlan> Modules { get; }

    public static Result<CourseRevision> Create(CourseRevisionInput input)
    {
        var (experiences, experienceErrors) = InputList.ParseCodes(input.Experiences, "experiences", CourseVersion.MaxItems, ExperienceCode.Create);
        var (tags, tagErrors) = InputList.ParseCodes(input.Tags, "tags", CourseVersion.MaxItems, DictionaryCode.Create);
        var (modules, moduleErrors) = ModulePlan.ParseList(input.Modules);
        List<ValidationError> errors =
        [
            .. FieldRules.Required("title", input.Title, CourseVersion.TitleMaxLength),
            .. FieldRules.MaxLength("level", input.Level, CourseVersion.ShortCodeMaxLength),
            .. FieldRules.MaxLength("ageBand", input.AgeBand, CourseVersion.ShortCodeMaxLength),
            .. FieldRules.AtLeast("durationSec", input.DurationSec, 0),
            .. experienceErrors,
            .. tagErrors,
            .. moduleErrors,
        ];
        if (errors.Count > 0 || input.Title is null) return Failure.Validation(errors);
        return new CourseRevision(
            input.Title.Trim(), input.Summary, input.DurationSec, input.Level, input.AgeBand, input.ReviewDueAt, input.IsMajorChange,
            experiences, tags, modules);
    }
}
