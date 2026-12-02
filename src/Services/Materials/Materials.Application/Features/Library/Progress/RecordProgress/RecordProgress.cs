using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Progress.RecordProgress;

/// <summary>
/// Zdarzenie klienta <c>progress</c>: procent, pozycja czytania w języku wersji i przyrost czasu — każde opcjonalne. Wysyła je
/// partia (<c>IngestClientEvents</c>); <paramref name="OccurredAt"/> to czas klienta przycięty do czasu serwera.
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record RecordProgress(
    Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId, Guid VersionId,
    int? ProgressPercent, int? Position, int? TimeSpentSecDelta)
    : ICommand, IRerunnableCommand;
