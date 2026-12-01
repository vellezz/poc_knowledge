namespace Materials.Catalog.Application.Versions;

/// <summary>
/// Pełny stan szkicu wysyłany przez panel. Kolekcje zastępują poprzednie w całości; kolejność list
/// (<see cref="Persons"/>, <see cref="Sources"/>, <see cref="FollowUps"/>) to ich <c>Order</c>.
/// Kody zewnętrzne (<see cref="FollowUpItem.Code"/>, <see cref="RequiredQuizCodes"/>) to GUID-y w base62 (D19).
/// </summary>
public sealed record SaveVersionCommand(
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    DateOnly? ReviewDueAt, bool IsMajorChange,
    int? CompletionPercent, int? CompletionMinSec,
    string? MinAppVersion, bool AllowOffline, long? OfflineSizeBytes,
    string BodyMarkdown,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags,
    IReadOnlyList<PersonRef> Persons,
    IReadOnlyList<SourceItem> Sources,
    IReadOnlyList<FollowUpItem> FollowUps,
    IReadOnlyList<string>? RequiredQuizCodes = null);

/// <summary>Osoba w podpisie wersji; <see cref="Role"/> to <c>author|reviewer</c>.</summary>
public sealed record PersonRef(string PersonCode, string Role);

/// <summary>Pozycja bibliografii; <see cref="Code"/> to cel odnośnika <c>cite:</c>.</summary>
public sealed record SourceItem(string Code, string Text, string? Url, string? Doi);

/// <summary>
/// Pozycja listy „co dalej”: <see cref="Kind"/> to <c>quiz|exercise|test|tool</c>, <see cref="Code"/> to base62,
/// <see cref="Role"/> to <c>checks|suggests</c> albo brak (domyślna wg rodzaju).
/// <see cref="RequiredForCompletion"/> wolno ustawić tylko dla quizu.
/// </summary>
public sealed record FollowUpItem(string Kind, string Code, string? Label, string? Role, bool RequiredForCompletion);
