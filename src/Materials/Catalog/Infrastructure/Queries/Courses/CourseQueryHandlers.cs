using Materials.Catalog.Application.Features.Courses;
using Materials.Catalog.Application.Features.Workflow;
using Materials.Catalog.Infrastructure.Queries.Workflow;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Infrastructure.Queries.Courses;

internal sealed class CourseQueryHandlers(CourseQueries courses, CourseVersionQueries versions, WorkflowQueries queries)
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
