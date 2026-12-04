using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;
using MediatR;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

internal sealed class SaveCourseVersionHandler(
    ICourseVersionRepository versions, ICourseRepository courses, ReferenceCheck references, IMarkupProcessor markupProcessor,
    ICurrentUser user, TimeProvider clock, IUnitOfWork unitOfWork)
    : IRequestHandler<SaveCourseVersionCommand, Result<SavedCourseVersion>>
{
    public async Task<Result<SavedCourseVersion>> Handle(SaveCourseVersionCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireEditor().TryGetValue(out var editor, out var noEditor)) return noEditor;
        if (!command.Input.ToRevision().TryGetValue(out var revision, out var invalid)) return invalid;
        var version = await versions.GetForRevisionAsync(CourseVersionId.From(command.VersionId), cancellationToken);
        if (version is null) return EditorialVersionErrors.NotFound(command.VersionId);
        var course = await courses.GetAsync(version.CourseId, cancellationToken);
        if (course is null) return EditorialVersionErrors.NotFound(command.VersionId);
        if (version.RowVersion != command.RowVersion) return PersistenceConflicts.ConcurrencyConflict;
        var markup = markupProcessor.Process(command.Input.BodyMarkdown ?? string.Empty);
        var unknownCodes = await references.FindUnknownAsync(version.Language, revision, markup, cancellationToken);
        var revised = CourseLifecycle.Revise(course, version, editor, revision, markup, unknownCodes, clock.GetUtcNow());
        if (revised.TryGetFailure(out var failure)) return failure;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new SavedCourseVersion(WrittenVersion.From(version), version.Body.Markdown, await versions.IsStaleAsync(version, cancellationToken));
    }
}
