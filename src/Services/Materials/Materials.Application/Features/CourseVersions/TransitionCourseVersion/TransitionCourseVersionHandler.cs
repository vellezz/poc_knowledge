using System.Diagnostics;
using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Workflow;
using MediatR;

namespace Materials.Application.Features.CourseVersions.TransitionCourseVersion;

internal sealed class TransitionCourseVersionHandler(
    ICourseVersionRepository versions, ICourseRepository courses, IContentVersionRepository contentVersions, ICurrentUser user, TimeProvider clock, IUnitOfWork unitOfWork)
    : IRequestHandler<TransitionCourseVersionCommand, Result<WrittenVersion>>
{
    public async Task<Result<WrittenVersion>> Handle(TransitionCourseVersionCommand command, CancellationToken cancellationToken)
    {
        if (!EnumText.TryParse<VersionState>(command.To, out var target)) return EditorialVersionErrors.UnknownTargetState;
        var version = await versions.GetAsync(CourseVersionId.From(command.VersionId), cancellationToken);
        if (version is null) return EditorialVersionErrors.NotFound(command.VersionId);
        var course = await courses.GetAsync(version.CourseId, cancellationToken);
        if (course is null) return EditorialVersionErrors.NotFound(command.VersionId);
        var editor = user.AsEditor();
        var now = clock.GetUtcNow();
        var transitioned = target switch
        {
            VersionState.InReview => version.SubmitForReview(editor, command.Comment, now),
            VersionState.Approved => version.Approve(editor, command.Comment, now),
            VersionState.Draft => version.ReturnToDraft(editor, command.Comment, now),
            VersionState.Published => CourseLifecycle.Publish(
                course,
                version,
                await versions.FindPublishedAsync(version.CourseId, version.Language, cancellationToken),
                editor,
                command.Comment,
                await contentVersions.PublishedInAsync(version.LessonContentIds, version.Language, cancellationToken),
                now),
            VersionState.Withdrawn => version.Withdraw(course.Slug, editor, command.Comment, now),
            _ => throw new UnreachableException($"Stan docelowy {target} nie ma przejścia."),
        };
        if (transitioned.TryGetFailure(out var failure)) return failure;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return WrittenVersion.From(version);
    }
}
