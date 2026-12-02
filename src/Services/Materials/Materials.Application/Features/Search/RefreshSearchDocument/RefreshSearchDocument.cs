using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Search.RefreshSearchDocument;

/// <summary>
/// Uzgodnienie dokumentu wyszukiwania materiału w języku z obecnym stanem katalogu: materiał opublikowany w tym języku
/// jest wstawiany (albo nadpisywany), inaczej usuwany z indeksu. Wysyła ją wyłącznie konsument własnych zdarzeń
/// <c>ContentPublished</c>/<c>ContentWithdrawn</c> w Workerze (tożsamość systemowa); żadne API HTTP jej nie udostępnia.
/// Uzgadnia stan, nie odtwarza zdarzenia, więc powtórzenie i zła kolejność wiadomości są nieszkodliwe. Niedostępny silnik
/// to wyjątek <c>SearchUnavailableException</c>: konsument ponawia wiadomość.
/// </summary>
[RequiresScope(MaterialsScopes.SearchReindex)]
public sealed record RefreshSearchDocument(Guid ContentId, LanguageCode Language) : IRequest<Result>;
