using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library.Completion;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Quizzes;
using MediatR;

namespace Materials.Application.Features.Library.Progress.OpenContent;

internal sealed class OpenContentHandler(
    IUserLock userLock, IContentProgressRepository progresses,
    IQuizCompletionRepository quizzes, ICatalogFacts catalog, CourseCompletion courses, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<OpenContentCommand, Result>
{
    public async Task<Result> Handle(OpenContentCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        var version = await catalog.GetVersionAsync(command.VersionId, cancellationToken);
        if (version is null) return LibraryErrors.UnknownContent;
        if (version.ContentId != command.ContentId) return LibraryErrors.VersionOfAnotherContent;
        if (!version.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        await userLock.TakeAsync(userId, cancellationToken);
        var progress = await progresses.FindAsync(userId, command.ContentId, cancellationToken) ?? progresses.Add(ContentProgress.Start(userId, command.ContentId, command.OccurredAt));
        var passed = PassedQuizzes.Of(await quizzes.PassedAmongAsync(userId, version.RequiredQuizIds, cancellationToken));
        progress.Open(version, ProgressReport.Opening(command.OccurredAt, clock.GetUtcNow()), passed);
        await courses.NoteContentsCompletedAsync(userId, [progress], cancellationToken);
        return Result.Success();
    }
}
