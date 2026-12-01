using Materials.Shared.Domain;
using MediatR;

namespace Materials.Activity.Application.Features.Ingest;

/// <summary>
/// Partia zdarzeń klienta zalogowanego użytkownika (<paramref name="UserId"/> z <c>sub</c>) w experience z tokenu.
/// Jedyna droga zapisu Aktywności, także online (partia z jednym zdarzeniem).
/// </summary>
public sealed record IngestClientEvents(string UserId, string Experience, IReadOnlyList<ClientEvent> Events)
    : IRequest<Result<IReadOnlyList<ClientEventResult>>>
{
    public const int MaxEvents = 200;
    public const string InvalidBatch = "invalid_batch";
    public const string RetryLater = "retry_later";
}
