using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

/// <summary>
/// Partia zdarzeń klienta zalogowanego użytkownika (<c>POST /v1/me/events</c>) w experience żądania. Jedyna droga zapisu
/// Aktywności, także online (partia z jednym zdarzeniem). <paramref name="Experience"/> to parametr żądania zamieniony na kod
/// (<c>null</c>: brak albo zły format; razem z kodem spoza słownika — 400 <c>invalid_experience</c>). <paramref name="Events"/> to <c>null</c>, gdy partia
/// z sieci jest źle zbudowana (brak listy albo pól wymaganych zdarzenia) — wtedy 400 <c>invalid_batch</c>.
/// </summary>
/// <remarks>
/// Partia nie jest komendą: każde zdarzenie to osobna komenda z własną transakcją (<see cref="ClientEventCommands"/>), więc
/// zdarzenia zatwierdzone przed przerwaniem partii zostają, a ponowiona partia dostaje dla nich <c>duplicate</c>.
/// </remarks>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record IngestClientEvents(ExperienceCode? Experience, IReadOnlyList<ClientEvent>? Events) : IRequest<Result<IReadOnlyList<ClientEventResult>>>
{
    public const int MaxEvents = 200;
}
