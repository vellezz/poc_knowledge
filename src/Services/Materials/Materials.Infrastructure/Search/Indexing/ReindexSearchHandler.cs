using Materials.Application.Features.Search.ReindexSearch;
using Materials.Application.Search;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Infrastructure.Search.Indexing;

/// <summary>
/// Nieniszcząca przebudowa indeksu języka (naprawa utraconego indeksu, zmiana nazw tagów). Wyniki pozostają
/// kompletne w jej trakcie, bo nic nie jest czyszczone z góry:
/// <list type="number">
/// <item>sprawdzenie indeksu i ustawień z pominięciem pamięci procesu (założenie, poprawa);</item>
/// <item>wstawienie dokumentów wszystkich materiałów opublikowanych teraz w języku, partiami po <see cref="ReindexBatchSize"/>
/// (zapamiętując, którą wersję każdego zaindeksowano) — ich liczba to wynik <c>indexed</c>;</item>
/// <item>usunięcie dokumentów, których silnik ma więcej niż ta przebudowa wstawiła;</item>
/// <item>dogonienie zmian z czasu przebudowy: ponowny odczyt opublikowanych wersji i uzgodnienie (jak subskrybent)
/// każdego materiału, którego opublikowana wersja jest inna niż zaindeksowana albo którego już nie ma.</item>
/// </list>
/// Krok 4 naprawia także dokument usunięty w kroku 3, gdy materiał opublikowano (i zaindeksowano zdarzeniem) w trakcie.
/// </summary>
internal sealed class ReindexSearchHandler(ISearchIndexMaintenance maintenance, SearchSourceService source)
    : IRequestHandler<ReindexSearch, Result<ReindexResult>>
{
    public const int ReindexBatchSize = 100;

    public async Task<Result<ReindexResult>> Handle(ReindexSearch request, CancellationToken ct)
    {
        if (await SearchLanguages.FailureAsync(source, request.Language, ct) is { } failure)
        {
            return failure;
        }

        var language = request.Language!.Value;
        await maintenance.EnsureIndexAsync(language, ct);

        var indexedVersions = new Dictionary<Guid, Guid>();
        var published = await source.ListPublishedVersionsAsync(language, ct);
        await UpsertAsync(language, [.. published.Keys.Order()], indexedVersions, ct);
        var indexed = indexedVersions.Count;

        var inEngine = await maintenance.ListDocumentIdsAsync(language, ct);
        await maintenance.RemoveBatchAsync(language, [.. inEngine.Where(id => !indexedVersions.ContainsKey(id))], ct);

        var now = await source.ListPublishedVersionsAsync(language, ct);
        var changed = now.Where(p => !indexedVersions.TryGetValue(p.Key, out var version) || version != p.Value).Select(p => p.Key).ToList();
        var gone = indexedVersions.Keys.Where(id => !now.ContainsKey(id)).ToList();
        await UpsertAsync(language, changed, indexedVersions, ct);
        await maintenance.RemoveBatchAsync(language, gone, ct);

        return new ReindexResult(indexed);
    }

    /// <summary>
    /// Wstawia obecny stan wskazanych materiałów partiami; materiał, który w międzyczasie przestał być opublikowany,
    /// jest usuwany z indeksu. Zapisuje zaindeksowane wersje.
    /// </summary>
    private async Task UpsertAsync(LanguageCode language, IReadOnlyList<Guid> contentIds, Dictionary<Guid, Guid> indexedVersions, CancellationToken ct)
    {
        foreach (var batch in contentIds.Chunk(ReindexBatchSize))
        {
            var contents = await source.GetPublishedAsync(batch, language, ct);
            await maintenance.IndexBatchAsync(language, [.. contents.Select(SearchDocuments.From)], ct);
            foreach (var content in contents)
            {
                indexedVersions[content.ContentId] = content.VersionId;
            }

            await maintenance.RemoveBatchAsync(language, [.. batch.Except(contents.Select(c => c.ContentId))], ct);
        }
    }
}
