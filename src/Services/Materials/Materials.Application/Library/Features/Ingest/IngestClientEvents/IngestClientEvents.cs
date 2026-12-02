using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Library.Features.Ingest;

/// <summary>
/// Partia zdarzeń klienta zalogowanego użytkownika (<paramref name="UserId"/> z <c>sub</c>) w experience z tokenu.
/// Jedyna droga zapisu Aktywności, także online (partia z jednym zdarzeniem). <paramref name="Events"/> to <c>null</c>,
/// gdy partia z sieci jest źle zbudowana (brak listy albo pól wymaganych zdarzenia) — wtedy 400 <c>invalid_batch</c>.
/// </summary>
public sealed record IngestClientEvents(string UserId, string Experience, IReadOnlyList<ClientEvent>? Events)
    : IRequest<Result<IReadOnlyList<ClientEventResult>>>
{
    public const int MaxEvents = 200;
    public const string InvalidBatch = "invalid_batch";
    public const string RetryLater = "retry_later";
}
