using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Progress.OpenContent;

/// <summary>
/// Zdarzenie klienta <c>content_opened</c>: użytkownik otworzył materiał w wersji. Wysyła je partia
/// (<c>IngestClientEvents</c>); <paramref name="OccurredAt"/> to czas klienta przycięty do czasu serwera.
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record OpenContent(Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId, Guid VersionId)
    : ICommand, IRerunnableCommand;
