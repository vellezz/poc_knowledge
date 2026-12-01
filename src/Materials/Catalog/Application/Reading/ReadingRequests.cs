using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Reading;

/// <summary>Lista materiałów czytelnika (<c>GET /v1/contents</c>).</summary>
public sealed record ListPublishedContents(ReaderContext Reader, ContentListQuery Query) : IRequest<Result<Page<ContentSummary>>>;

/// <summary>Szczegóły materiału (<c>GET /v1/contents/{slug}</c>).</summary>
public sealed record GetPublishedContent(ReaderContext Reader, string Slug) : IRequest<Result<ContentDetail>>;

/// <summary>Wiele materiałów naraz (<c>POST /v1/contents/batch</c>).</summary>
public sealed record GetContentBatch(ReaderContext Reader, IReadOnlyList<Guid>? Ids, IReadOnlyList<string>? Slugs)
    : IRequest<Result<IReadOnlyList<ContentSummary>>>;

/// <summary>Paczka offline (<c>GET /v1/contents/{slug}/offline</c>).</summary>
public sealed record GetOfflinePackage(ReaderContext Reader, string Slug) : IRequest<Result<OfflinePackage>>;

/// <summary>Synchronizacja różnicowa (<c>GET /v1/sync?since</c>).</summary>
public sealed record SyncContents(ReaderContext Reader, string? Since) : IRequest<Result<SyncResult>>;

/// <summary>Lista kursów czytelnika (<c>GET /v1/courses</c>).</summary>
public sealed record ListPublishedCourses(ReaderContext Reader, CourseListQuery Query) : IRequest<Result<Page<CourseSummary>>>;

/// <summary>Szczegóły kursu (<c>GET /v1/courses/{slug}</c>).</summary>
public sealed record GetPublishedCourse(ReaderContext Reader, string Slug) : IRequest<Result<CourseDetail>>;

/// <summary>Opublikowane materiały wskazujące kod (<c>GET /v1/references</c>).</summary>
public sealed record FindReferencingContents(ReaderContext Reader, string? Kind, string? Code, string? Role, string? Cursor, int? Limit)
    : IRequest<Result<Page<ContentSummary>>>;

/// <summary>Wersje używające kodu, dla panelu (<c>GET /admin/where-used</c>).</summary>
public sealed record FindWhereUsed(string? Kind, string? Code) : IRequest<Result<IReadOnlyList<WhereUsedItem>>>;

internal sealed class ReadingRequestHandlers(
    ContentReadService contents, CourseReadService courses, SyncService sync, ReferenceQueryService references)
    : IRequestHandler<ListPublishedContents, Result<Page<ContentSummary>>>,
      IRequestHandler<GetPublishedContent, Result<ContentDetail>>,
      IRequestHandler<GetContentBatch, Result<IReadOnlyList<ContentSummary>>>,
      IRequestHandler<GetOfflinePackage, Result<OfflinePackage>>,
      IRequestHandler<SyncContents, Result<SyncResult>>,
      IRequestHandler<ListPublishedCourses, Result<Page<CourseSummary>>>,
      IRequestHandler<GetPublishedCourse, Result<CourseDetail>>,
      IRequestHandler<FindReferencingContents, Result<Page<ContentSummary>>>,
      IRequestHandler<FindWhereUsed, Result<IReadOnlyList<WhereUsedItem>>>
{
    public Task<Result<Page<ContentSummary>>> Handle(ListPublishedContents request, CancellationToken ct)
        => contents.ListAsync(request.Reader, request.Query, ct);

    public Task<Result<ContentDetail>> Handle(GetPublishedContent request, CancellationToken ct)
        => contents.GetAsync(request.Reader, request.Slug, ct);

    public Task<Result<IReadOnlyList<ContentSummary>>> Handle(GetContentBatch request, CancellationToken ct)
        => contents.BatchAsync(request.Reader, request.Ids, request.Slugs, ct);

    public Task<Result<OfflinePackage>> Handle(GetOfflinePackage request, CancellationToken ct)
        => contents.GetOfflineAsync(request.Reader, request.Slug, ct);

    public Task<Result<SyncResult>> Handle(SyncContents request, CancellationToken ct)
        => sync.SyncAsync(request.Reader, request.Since, ct);

    public Task<Result<Page<CourseSummary>>> Handle(ListPublishedCourses request, CancellationToken ct)
        => courses.ListAsync(request.Reader, request.Query, ct);

    public Task<Result<CourseDetail>> Handle(GetPublishedCourse request, CancellationToken ct)
        => courses.GetAsync(request.Reader, request.Slug, ct);

    public Task<Result<Page<ContentSummary>>> Handle(FindReferencingContents request, CancellationToken ct)
        => references.FindAsync(request.Reader, request.Kind, request.Code, request.Role, request.Cursor, request.Limit, ct);

    public Task<Result<IReadOnlyList<WhereUsedItem>>> Handle(FindWhereUsed request, CancellationToken ct)
        => references.WhereUsedAsync(request.Kind, request.Code, ct);
}
