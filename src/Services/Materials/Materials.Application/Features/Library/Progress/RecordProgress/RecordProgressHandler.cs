using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library.Completion;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Quizzes;
using MediatR;

namespace Materials.Application.Features.Library.Progress.RecordProgress;

internal sealed class RecordProgressHandler(
    IUserLock userLock, IContentProgressRepository progresses,
    IQuizCompletionRepository quizzes, ICatalogFacts catalog, CourseCompletion courses, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<RecordProgressCommand, Result>
{
    public async Task<Result> Handle(RecordProgressCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        var reported = ProgressReport.Create(command.OccurredAt, clock.GetUtcNow(), command.ProgressPercent, command.Position, command.TimeSpentSecDelta);
        if (!reported.TryGetValue(out var report, out var invalid)) return invalid;
        var version = await catalog.GetVersionAsync(command.VersionId, cancellationToken);
        if (version is null) return LibraryErrors.UnknownContent;
        if (version.Admits(command.ContentId, command.Experience).TryGetFailure(out var refused)) return refused;
        await userLock.TakeAsync(userId, cancellationToken);
        var progress = await progresses.FindAsync(userId, command.ContentId, cancellationToken);
        if (progress is null)
        {
            progress = ContentProgress.Start(userId, command.ContentId, command.OccurredAt);
            progresses.Add(progress);
        }

        var passed = PassedQuizzes.Of(await quizzes.PassedAmongAsync(userId, version.RequiredQuizIds, cancellationToken));
        progress.Report(version, report, passed);
        await courses.NoteContentsCompletedAsync(userId, [progress], cancellationToken);
        return Result.Success();
    }
}
