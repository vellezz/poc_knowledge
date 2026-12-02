using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Checklists.MarkChecklistItem;

/// <summary>
/// Zdarzenie klienta <c>checklist_item</c>: odhaczenie albo odznaczenie pozycji listy w treści wersji. Wysyła je partia
/// (<c>IngestClientEvents</c>); <paramref name="OccurredAt"/> to czas klienta przycięty do czasu serwera.
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record MarkChecklistItem(
    Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId, Guid VersionId, string BlockId, string ItemId, bool Done)
    : ICommand, IRerunnableCommand;
