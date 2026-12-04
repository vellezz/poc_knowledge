using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Infrastructure.Search;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Infrastructure.Search.Indexing;

internal sealed class RefreshSearchDocumentHandler(SearchSourceService source, ISearchIndex index) : IRequestHandler<RefreshSearchDocumentCommand, Result>
{
    public async Task<Result> Handle(RefreshSearchDocumentCommand request, CancellationToken ct)
    {
        var current = await source.GetPublishedAsync(request.ContentId, request.Language, ct);
        if (current is null) await index.RemoveAsync(request.ContentId, request.Language, ct);
        else await index.IndexAsync(SearchDocuments.From(current), ct);
        return Result.Success();
    }
}
