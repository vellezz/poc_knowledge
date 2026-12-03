using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Markup;

namespace Materials.Domain.ContentVersions;

public sealed record ContentRevision
{
    private ContentRevision(
        string title, string? summary, int? durationSec, string? level, string? ageBand, DateOnly? reviewDueAt, bool isMajorChange,
        CompletionRule completion, string? minAppVersion, bool allowOffline, long? offlineSizeBytes,
        IReadOnlyList<ExperienceCode> experiences, IReadOnlyList<DictionaryCode> tags, IReadOnlyList<PersonCredit> persons,
        IReadOnlyList<SourceEntry> sources, IReadOnlyList<FollowUpEntry> followUps, IReadOnlySet<Guid> requiredQuizIds)
    {
        Title = title;
        Summary = summary;
        DurationSec = durationSec;
        Level = level;
        AgeBand = ageBand;
        ReviewDueAt = reviewDueAt;
        IsMajorChange = isMajorChange;
        Completion = completion;
        MinAppVersion = minAppVersion;
        AllowOffline = allowOffline;
        OfflineSizeBytes = offlineSizeBytes;
        Experiences = experiences;
        Tags = tags;
        Persons = persons;
        Sources = sources;
        FollowUps = followUps;
        RequiredQuizIds = requiredQuizIds;
    }

    public static ContentRevision Empty { get; } = new(
        string.Empty, null, null, null, null, null, false, CompletionRule.None, null, false, null, [], [], [], [], [], new HashSet<Guid>());

    public string Title { get; }

    public string? Summary { get; }

    public int? DurationSec { get; }

    public string? Level { get; }

    public string? AgeBand { get; }

    public DateOnly? ReviewDueAt { get; }

    public bool IsMajorChange { get; }

    public CompletionRule Completion { get; }

    public string? MinAppVersion { get; }

    public bool AllowOffline { get; }

    public long? OfflineSizeBytes { get; }

    public IReadOnlyList<ExperienceCode> Experiences { get; }

    public IReadOnlyList<DictionaryCode> Tags { get; }

    public IReadOnlyList<PersonCredit> Persons { get; }

    public IReadOnlyList<SourceEntry> Sources { get; }

    public IReadOnlyList<FollowUpEntry> FollowUps { get; }

    public IReadOnlySet<Guid> RequiredQuizIds { get; }

    public static Result<ContentRevision> Create(ContentRevisionInput input)
    {
        const int maxItems = ContentVersion.MaxItems;
        var completion = CompletionRule.Create(input.CompletionPercent, input.CompletionMinSec);
        var (experiences, experienceErrors) = InputList.ParseCodes(input.Experiences, "experiences", maxItems, ExperienceCode.Create);
        var (tags, tagErrors) = InputList.ParseCodes(input.Tags, "tags", maxItems, DictionaryCode.Create);
        var (persons, personErrors) = InputList.Parse(input.Persons, "persons", maxItems, PersonCredit.KeyOf, PersonCredit.Create);
        var (sources, sourceErrors) = InputList.Parse(input.Sources, "sources", maxItems, SourceEntry.KeyOf, SourceEntry.Create);
        var (requiredQuizzes, requiredQuizErrors) = InputList.Parse(input.RequiredQuizCodes, "requiredQuizCodes", maxItems, _ => null, RequiredQuiz);
        var requiredQuizIds = requiredQuizzes.ToHashSet();
        var (followUps, followUpErrors) = InputList.Parse(
            input.FollowUps, "followUps", maxItems, FollowUpEntry.KeyOf, (followUp, field, repeated) => FollowUpEntry.Create(followUp, field, repeated, requiredQuizIds));
        List<ValidationError> errors =
        [
            .. FieldRules.Required("title", input.Title, ContentVersion.TitleMaxLength),
            .. FieldRules.MaxLength("level", input.Level, ContentVersion.ShortCodeMaxLength),
            .. FieldRules.MaxLength("ageBand", input.AgeBand, ContentVersion.ShortCodeMaxLength),
            .. FieldRules.MaxLength("minAppVersion", input.MinAppVersion, ContentVersion.MinAppVersionMaxLength),
            .. FieldRules.AtLeast("durationSec", input.DurationSec, 0),
            .. FieldRules.AtLeast("offlineSizeBytes", input.OfflineSizeBytes, 0),
            .. completion.Failure?.Errors ?? [],
            .. experienceErrors,
            .. tagErrors,
            .. personErrors,
            .. sourceErrors,
            .. followUpErrors,
            .. requiredQuizErrors,
        ];
        if (errors.Count > 0 || input.Title is null || !completion.TryGetValue(out var completionRule, out _)) return Failure.Validation(errors);
        requiredQuizIds.UnionWith(followUps.Where(f => f.RequiredForCompletion).Select(f => f.ExternalId));
        return new ContentRevision(
            input.Title.Trim(), input.Summary, input.DurationSec, input.Level, input.AgeBand, input.ReviewDueAt, input.IsMajorChange,
            completionRule, input.MinAppVersion, input.AllowOffline, input.OfflineSizeBytes,
            experiences, tags, persons, sources, followUps, requiredQuizIds);
    }

    public static ContentRevision CopyOf(ContentVersion source) => new(
        source.Title, source.Summary, source.DurationSec, source.Level, source.AgeBand,
        source.ReviewDueAt, isMajorChange: false,
        source.Completion,
        source.MinAppVersion, source.AllowOffline, source.OfflineSizeBytes,
        [.. source.Experiences.Select(e => e.Code)],
        [.. source.Tags.Select(t => t.Code)],
        [.. source.People.OrderBy(p => p.Order).Select(p => new PersonCredit(p.Code, p.Role))],
        [.. source.Sources.OrderBy(s => s.Order).Select(s => new SourceEntry(s.Code, s.Text, s.Url, s.Doi))],
        [.. source.FollowUps.OrderBy(f => f.Order).Select(f => new FollowUpEntry(f.Kind, f.ExternalId, f.Label, f.Role, f.RequiredForCompletion))],
        source.References.Where(r => r is { Kind: ReferenceKind.Quiz, RequiredForCompletion: true, ExternalId: not null })
            .Select(r => r.ExternalId!.Value).ToHashSet());

    private static Result<Guid> RequiredQuiz(string? code, string field, bool repeated)
        => ExternalId.TryParse(code, out var id) ? id : Failure.Validation([.. FieldRules.ExternalCode(field, code)]);
}
