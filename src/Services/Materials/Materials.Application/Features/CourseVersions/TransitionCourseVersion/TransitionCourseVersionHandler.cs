using System.Diagnostics;
using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;

namespace Materials.Application.Features.CourseVersions.TransitionCourseVersion;

/// <summary>
/// Kontrakt kursów wskazuje operację stanem docelowym, więc handler tłumaczy stan na jedną metodę agregatu nazwaną
/// intencją. Wczytuje wersję i jej żywy kurs, a dla publikacji także bieżącą publikację linii i materiały lekcji
/// opublikowane w języku wersji. Walidator gwarantuje znany stan docelowy.
/// </summary>
internal sealed class TransitionCourseVersionHandler(
    ICourseVersionRepository versions, ICourseRepository courses, IContentVersionRepository contentVersions, ICurrentUser user, IClock clock)
    : ICommandHandler<TransitionCourseVersion>
{
    public async Task<Result> Handle(TransitionCourseVersion command, CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(CourseVersionId.From(command.VersionId), cancellationToken);
        var course = version is null ? null : await courses.GetAsync(version.CourseId, cancellationToken);
        if (version is null || course is null) return CourseVersionErrors.NotFound(command.VersionId);
        var editor = user.AsEditor();
        var now = clock.UtcNow;
        return EnumText.Parse<VersionState>(command.To ?? string.Empty) switch
        {
            VersionState.InReview => version.SubmitForReview(editor, command.Comment, now),
            VersionState.Approved => version.Approve(editor, command.Comment, now),
            VersionState.Draft => version.ReturnToDraft(editor, command.Comment, now),
            VersionState.Published => version.Publish(
                course,
                await versions.FindPublishedAsync(version.CourseId, version.Language, cancellationToken),
                editor,
                command.Comment,
                await contentVersions.PublishedInAsync(version.LessonContentIds, version.Language, cancellationToken),
                now),
            VersionState.Withdrawn => version.Withdraw(course, editor, command.Comment, now),
            _ => throw new UnreachableException("Walidator dopuszcza tylko znane stany docelowe."),
        };
    }
}
