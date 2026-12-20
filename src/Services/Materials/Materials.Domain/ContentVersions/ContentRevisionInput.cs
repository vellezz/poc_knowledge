namespace Materials.Domain.ContentVersions;

public sealed record ContentRevisionInput(
    string? Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    DateOnly? ReviewDueAt,
    int? CompletionPercent, int? CompletionMinSec,
    string? MinAppVersion,
    IReadOnlyList<string?>? Experiences, IReadOnlyList<string?>? Tags,
    IReadOnlyList<PersonCreditInput>? Persons,
    IReadOnlyList<SourceInput>? Sources,
    IReadOnlyList<FollowUpInput>? FollowUps,
    IReadOnlyList<string?>? RequiredQuizCodes);
