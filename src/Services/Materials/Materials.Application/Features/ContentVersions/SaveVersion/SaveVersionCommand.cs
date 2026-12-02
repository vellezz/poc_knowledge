using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

/// <summary>
/// Pełny stan szkicu wysyłany przez panel. Kolekcje zastępują poprzednie w całości; kolejność list
/// (<see cref="Persons"/>, <see cref="Sources"/>, <see cref="FollowUps"/>) to ich <c>Order</c>.
/// Kody zewnętrzne (<see cref="FollowUpItem.Code"/>, <see cref="RequiredQuizCodes"/>) to GUID-y w base62 (D19).
/// </summary>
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
