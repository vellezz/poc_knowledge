using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.CourseVersions;
using Materials.Domain.Workflow;
using MediatR;

namespace Materials.Application.Features.CourseVersions.ConfirmCourseTranslation;

internal sealed class ConfirmCourseTranslationHandler(ICourseVersionRepository versions, ICurrentUser user) : IRequestHandler<ConfirmCourseTranslationCommand, Result>
{
    public async Task<Result> Handle(ConfirmCourseTranslationCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireEditor().TryGetValue(out var editor, out var noEditor)) return noEditor;
        var version = await versions.GetAsync(CourseVersionId.From(command.VersionId), cancellationToken);
        if (version is null) return EditorialVersionErrors.NotFound(command.VersionId);
        var currentSource = await versions.FindCurrentSourceAsync(version, cancellationToken);
        return version.ConfirmTranslation(editor, currentSource);
    }
}
