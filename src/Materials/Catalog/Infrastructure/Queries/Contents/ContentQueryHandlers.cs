using Materials.Catalog.Application.Features.Contents;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Infrastructure.Queries.Contents;

internal sealed class ContentQueryHandlers(ContentQueries queries)
    : IRequestHandler<GetContent, Result<ContentDetail>>,
      IRequestHandler<ListContents, Result<Page<ContentListItem>>>
{
    public Task<Result<ContentDetail>> Handle(GetContent request, CancellationToken ct)
        => queries.GetAsync(request.ContentId, ct);

    public Task<Result<Page<ContentListItem>>> Handle(ListContents request, CancellationToken ct)
        => queries.ListAsync(request.State, request.Language, request.Q, request.Cursor, request.Limit, ct);
}
