using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Application.Search;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Infrastructure.Search.Indexing;

/// <summary>
/// Czyta obecny stan katalogu dla (materiał, język) i wstawia dokument, gdy materiał jest opublikowany w tym języku, a inaczej
/// go usuwa. Błąd silnika (także niezastosowana zmiana) to wyjątek — konsument ponawia wiadomość.
/// </summary>
internal sealed class RefreshSearchDocumentHandler(SearchSourceService source, ISearchIndex index) : IRequestHandler<RefreshSearchDocument, Result>
{
    public async Task<Result> Handle(RefreshSearchDocument request, CancellationToken ct)
    {
        var current = await source.GetPublishedAsync(request.ContentId, request.Language, ct);
        if (current is null) await index.RemoveAsync(request.ContentId, request.Language, ct);
        else await index.IndexAsync(SearchDocuments.From(current), ct);
        return Result.Success();
    }
}
