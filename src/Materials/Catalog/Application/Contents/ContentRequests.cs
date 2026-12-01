using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Contents;

/// <summary>Nowy materiał (<c>POST /admin/contents</c>).</summary>
public sealed record CreateContent(string? Slug, string? Type) : IRequest<Result<Guid>>;

/// <summary>Materiał z listą wersji (<c>GET /admin/contents/{id}</c>).</summary>
public sealed record GetContent(Guid ContentId) : IRequest<Result<ContentDetail>>;

/// <summary>Lista materiałów dla panelu (<c>GET /admin/contents</c>).</summary>
public sealed record ListContents(string? State, string? Language, string? Q, string? Cursor, int? Limit)
    : IRequest<Result<Page<ContentListItem>>>;

internal sealed class ContentRequestHandlers(ContentService service)
    : IRequestHandler<CreateContent, Result<Guid>>,
      IRequestHandler<GetContent, Result<ContentDetail>>,
      IRequestHandler<ListContents, Result<Page<ContentListItem>>>
{
    public Task<Result<Guid>> Handle(CreateContent request, CancellationToken ct)
        => service.CreateAsync(request.Slug, request.Type, ct);

    public Task<Result<ContentDetail>> Handle(GetContent request, CancellationToken ct)
        => service.GetAsync(request.ContentId, ct);

    public Task<Result<Page<ContentListItem>>> Handle(ListContents request, CancellationToken ct)
        => service.ListAsync(request.State, request.Language, request.Q, request.Cursor, request.Limit, ct);
}
