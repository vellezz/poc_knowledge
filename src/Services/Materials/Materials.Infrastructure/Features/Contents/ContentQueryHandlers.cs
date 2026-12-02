using Materials.Application.Features.Contents;
using Materials.Application.Features.Contents.GetContent;
using Materials.Application.Features.Contents.ListContents;
using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using MediatR;

namespace Materials.Infrastructure.Features.Contents;

internal sealed class ContentQueryHandlers(ContentQueries queries)
    : IRequestHandler<GetContent, Result<ContentDetail>>,
      IRequestHandler<ListContents, Result<Page<ContentListItem>>>
{
    public Task<Result<ContentDetail>> Handle(GetContent request, CancellationToken ct)
        => queries.GetAsync(request.ContentId, ct);

    public Task<Result<Page<ContentListItem>>> Handle(ListContents request, CancellationToken ct)
        => queries.ListAsync(request.State, request.Language, request.Q, request.Cursor, request.Limit, ct);
}
