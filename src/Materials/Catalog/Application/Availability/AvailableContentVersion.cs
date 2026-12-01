namespace Materials.Catalog.Application.Availability;

/// <param name="RequiredQuizIds">Quizy wymagane do ukończenia (odwołania <c>quiz</c> z <c>requiredForCompletion</c>), bez powtórzeń.</param>
public sealed record AvailableContentVersion(
    Guid ContentId,
    Guid VersionId,
    string Language,
    int? CompletionPercent,
    int? CompletionMinSec,
    IReadOnlyList<Guid> RequiredQuizIds,
    IReadOnlyList<string> Experiences);
