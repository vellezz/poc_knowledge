using Materials.Catalog.Application.Workflow;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Courses;

/// <summary>Nowy kurs (<c>POST /admin/courses</c>).</summary>
public sealed record CreateCourse(string? Slug) : IRequest<Result<Guid>>;

/// <summary>Kurs z listą wersji (<c>GET /admin/courses/{id}</c>).</summary>
public sealed record GetCourse(Guid CourseId) : IRequest<Result<CourseDetail>>;

/// <summary>Lista kursów dla panelu (<c>GET /admin/courses</c>).</summary>
public sealed record ListCourses(string? State, string? Language, string? Q, string? Cursor, int? Limit)
    : IRequest<Result<Page<CourseListItem>>>;

/// <summary>Nowa wersja kursu: pusty szkic, kopia albo tłumaczenie (<c>POST /admin/courses/{id}/versions</c>).</summary>
public sealed record CreateCourseVersion(Guid CourseId, string? Language, Guid? FromVersionId, string UserId) : IRequest<Result<CourseVersionCreated>>;

/// <summary>Zapis szkicu wersji kursu (<c>PUT /admin/course-versions/{id}</c>).</summary>
public sealed record SaveCourseVersion(Guid VersionId, byte[] RowVersion, SaveCourseVersionCommand Command, string UserId) : IRequest<Result<CourseSaveResult>>;

/// <summary>Wersja kursu dla panelu (<c>GET /admin/course-versions/{id}</c>).</summary>
public sealed record GetCourseVersion(Guid VersionId) : IRequest<Result<CourseVersionDetail>>;

/// <summary>Przejście wersji kursu (<c>POST /admin/course-versions/{id}/transitions</c>).</summary>
public sealed record TransitionCourseVersion(Guid VersionId, string? To, string? Comment, string UserId, string Role) : IRequest<Result<TransitionResult>>;

/// <summary>Dziennik obiegu wersji kursu (<c>GET /admin/course-versions/{id}/workflow-log</c>).</summary>
public sealed record GetCourseWorkflowLog(Guid VersionId) : IRequest<Result<IReadOnlyList<WorkflowLogItem>>>;

/// <summary>Miękkie usunięcie kursu (<c>DELETE /admin/courses/{id}</c>).</summary>
public sealed record DeleteCourse(Guid CourseId, string UserId) : IRequest<Result<Done>>;

internal sealed class CourseRequestHandlers(
    CourseService courses, CourseVersionService versions, WorkflowService workflow, WorkflowQueries queries, CourseDeletionService deletion)
    : IRequestHandler<CreateCourse, Result<Guid>>,
      IRequestHandler<GetCourse, Result<CourseDetail>>,
      IRequestHandler<ListCourses, Result<Page<CourseListItem>>>,
      IRequestHandler<CreateCourseVersion, Result<CourseVersionCreated>>,
      IRequestHandler<SaveCourseVersion, Result<CourseSaveResult>>,
      IRequestHandler<GetCourseVersion, Result<CourseVersionDetail>>,
      IRequestHandler<TransitionCourseVersion, Result<TransitionResult>>,
      IRequestHandler<GetCourseWorkflowLog, Result<IReadOnlyList<WorkflowLogItem>>>,
      IRequestHandler<DeleteCourse, Result<Done>>
{
    public Task<Result<Guid>> Handle(CreateCourse request, CancellationToken ct)
        => courses.CreateAsync(request.Slug, ct);

    public Task<Result<CourseDetail>> Handle(GetCourse request, CancellationToken ct)
        => courses.GetAsync(request.CourseId, ct);

    public Task<Result<Page<CourseListItem>>> Handle(ListCourses request, CancellationToken ct)
        => courses.ListAsync(request.State, request.Language, request.Q, request.Cursor, request.Limit, ct);

    public Task<Result<CourseVersionCreated>> Handle(CreateCourseVersion request, CancellationToken ct)
        => versions.CreateAsync(request.CourseId, request.Language, request.FromVersionId, request.UserId, ct);

    public Task<Result<CourseSaveResult>> Handle(SaveCourseVersion request, CancellationToken ct)
        => versions.SaveAsync(request.VersionId, request.RowVersion, request.Command, request.UserId, ct);

    public Task<Result<CourseVersionDetail>> Handle(GetCourseVersion request, CancellationToken ct)
        => versions.GetAsync(request.VersionId, ct);

    public Task<Result<TransitionResult>> Handle(TransitionCourseVersion request, CancellationToken ct)
    {
        var to = TransitionTarget.Parse(request.To);
        return to.IsSuccess
            ? workflow.TransitionCourseAsync(request.VersionId, to.Value, request.Comment, request.UserId, request.Role, ct)
            : Task.FromResult<Result<TransitionResult>>(to.Failure!);
    }

    public Task<Result<IReadOnlyList<WorkflowLogItem>>> Handle(GetCourseWorkflowLog request, CancellationToken ct)
        => queries.CourseLogAsync(request.VersionId, ct);

    public Task<Result<Done>> Handle(DeleteCourse request, CancellationToken ct)
        => deletion.DeleteAsync(request.CourseId, request.UserId, ct);
}
