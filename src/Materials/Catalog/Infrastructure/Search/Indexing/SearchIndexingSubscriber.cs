using Materials.Catalog.Application.Reading;
using Materials.Catalog.Application.Search;
using Materials.Contracts;
using Materials.Shared.Outbox;

namespace Materials.Catalog.Infrastructure.Search.Indexing;

/// <summary>
/// Zasila wyszukiwanie zdarzeniami publikacji i wycofania. Uzgadnia stan, nie odtwarza zdarzeń: oba zdarzenia
/// obsługuje tak samo — dla (materiał, język) zdarzenia czyta obecny stan Katalogu i wstawia dokument, gdy materiał jest
/// opublikowany w tym języku, a inaczej go usuwa. Dzięki temu powtórzenia i zła kolejność zdarzeń są nieszkodliwe.
/// Błąd silnika (także niezastosowana zmiana) to wyjątek: outbox zostawia wiadomość i ponawia ją później.
/// </summary>
public sealed class SearchIndexingSubscriber(SearchSourceService source, ISearchIndex index) : IEventSubscriber
{
    public bool Handles(Type messageType) => messageType == typeof(ContentPublished) || messageType == typeof(ContentWithdrawn);

    public async Task HandleAsync(object message, CancellationToken ct)
    {
        var (contentId, language) = message switch
        {
            ContentPublished published => (published.ContentId, published.Language),
            ContentWithdrawn withdrawn => (withdrawn.ContentId, withdrawn.Language),
            _ => throw new ArgumentException($"Nieobsługiwane zdarzenie {message.GetType().Name}.", nameof(message)),
        };

        var current = await source.GetPublishedAsync(contentId, language, ct);
        if (current is null)
        {
            await index.RemoveAsync(contentId, language, ct);
        }
        else
        {
            await index.IndexAsync(SearchDocuments.From(current), ct);
        }
    }
}
