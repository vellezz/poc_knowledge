using Materials.Catalog.Application.Workflow;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Courses;

/// <summary>Kurs z listą wersji (<c>GET /admin/courses/{id}</c>).</summary>
public sealed record GetCourse(Guid CourseId) : IRequest<Result<CourseDetail>>;

/// <summary>Lista kursów dla panelu (<c>GET /admin/courses</c>).</summary>
public sealed record ListCourses(string? State, string? Language, string? Q, string? Cursor, int? Limit)
    : IRequest<Result<Page<CourseListItem>>>;

/// <summary>Wersja kursu dla panelu (<c>GET /admin/course-versions/{id}</c>).</summary>
public sealed record GetCourseVersion(Guid VersionId) : IRequest<Result<CourseVersionDetail>>;

/// <summary>Dziennik obiegu wersji kursu (<c>GET /admin/course-versions/{id}/workflow-log</c>).</summary>
public sealed record GetCourseWorkflowLog(Guid VersionId) : IRequest<Result<IReadOnlyList<WorkflowLogItem>>>;

internal sealed class CourseRequestHandlers(CourseService courses, CourseVersionService versions, WorkflowQueries queries)
    : IRequestHandler<GetCourse, Result<CourseDetail>>,
      IRequestHandler<ListCourses, Result<Page<CourseListItem>>>,
      IRequestHandler<GetCourseVersion, Result<CourseVersionDetail>>,
      IRequestHandler<GetCourseWorkflowLog, Result<IReadOnlyList<WorkflowLogItem>>>
{
    public Task<Result<CourseDetail>> Handle(GetCourse request, CancellationToken ct)
        => courses.GetAsync(request.CourseId, ct);

    public Task<Result<Page<CourseListItem>>> Handle(ListCourses request, CancellationToken ct)
        => courses.ListAsync(request.State, request.Language, request.Q, request.Cursor, request.Limit, ct);

    public Task<Result<CourseVersionDetail>> Handle(GetCourseVersion request, CancellationToken ct)
        => versions.GetAsync(request.VersionId, ct);

    public Task<Result<IReadOnlyList<WorkflowLogItem>>> Handle(GetCourseWorkflowLog request, CancellationToken ct)
        => queries.CourseLogAsync(request.VersionId, ct);
}
