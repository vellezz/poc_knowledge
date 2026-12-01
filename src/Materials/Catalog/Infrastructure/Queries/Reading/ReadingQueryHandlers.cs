using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Infrastructure.Queries.Reading;

internal sealed class ReadingQueryHandlers(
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
