using Materials.Application.Editorial;
using Materials.Application.Features.Courses;
using Materials.Application.Features.Courses.GetCourse;
using Materials.Application.Features.Courses.ListCourses;
using Materials.Application.Features.CourseVersions.GetCourseVersion;
using Materials.Application.Features.CourseVersions.GetCourseWorkflowLog;
using Materials.Infrastructure.Features.Workflow;
using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using MediatR;

namespace Materials.Infrastructure.Features.Courses;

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
