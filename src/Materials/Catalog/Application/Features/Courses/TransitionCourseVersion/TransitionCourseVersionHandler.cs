using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.Features.Workflow;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.CourseVersions;
using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Courses;

/// <summary>Obieg wersji kursu: blokady publikacji z <see cref="CoursePublicationGuards"/> i zdarzenia publikacji/wycofania.</summary>
internal sealed class TransitionCourseVersionHandler(
    ICourseRepository courses, ICourseVersionRepository versions, IContentVersionRepository contentVersions,
    ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence, TimeProvider clock)
    : EditorialTransitionHandler<CourseVersion, CourseVersionId, Course, CourseId>(courses, versions, unitOfWork, persistence, clock),
      IRequestHandler<TransitionCourseVersion, Result<TransitionResult>>
{
    public Task<Result<TransitionResult>> Handle(TransitionCourseVersion request, CancellationToken ct)
        => TransitionAsync(CourseVersionId.From(request.VersionId), request.To, request.Comment, new EditorialActor(request.UserId, request.Role), ct);

    protected override CourseId ParentOf(CourseVersion version) => version.CourseId;

    protected override async Task<Failure?> CheckPublicationAsync(CourseVersion version, CancellationToken ct)
    {
        var checkedVersion = CoursePublicationGuards.CheckVersion(version);
        if (!checkedVersion.IsSuccess)
        {
            return checkedVersion.Failure;
        }

        var published = await contentVersions.PublishedInAsync(CoursePublicationGuards.LessonContents(version), version.Language, ct);
        return CoursePublicationGuards.CheckLessonsPublished(version, published).Failure;
    }

    protected override void Apply(
        CourseVersion version, WorkflowStep step, Course parent, IReadOnlyCollection<CourseVersionId> superseded, DateTimeOffset now)
        => version.ApplyTransition(step, parent, superseded, now);
}
