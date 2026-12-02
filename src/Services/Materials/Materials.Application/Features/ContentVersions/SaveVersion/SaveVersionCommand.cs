using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

public sealed record SaveVersionCommand(
    [property: ContractRequired] string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    DateOnly? ReviewDueAt, bool IsMajorChange,
    int? CompletionPercent, int? CompletionMinSec,
    string? MinAppVersion, bool AllowOffline, long? OfflineSizeBytes,
    string BodyMarkdown,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags,
    IReadOnlyList<PersonRef> Persons,
    IReadOnlyList<SourceItem> Sources,
    IReadOnlyList<FollowUpItem> FollowUps,
    IReadOnlyList<string>? RequiredQuizCodes = null);
