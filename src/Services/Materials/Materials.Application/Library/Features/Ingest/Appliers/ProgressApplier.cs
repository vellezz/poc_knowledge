using Materials.Application.Library.Common;
using Materials.Application.Library.Courses;
using Materials.Application.Library.Features.Completion;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Progress;

namespace Materials.Application.Library.Features.Ingest.Appliers;

/// <summary>
/// <c>progress</c>: procent i pozycja biorą maksimum, czas się sumuje (<see cref="ProgressSnapshot.Merge"/>); potem sprawdzenie
/// ukończenia w tej samej transakcji.
/// </summary>
internal sealed class ProgressApplier(
    EventChecks checks, EnrollmentService enrollments, IContentProgressRepository progressStore, ContentCompletion completion,
    IActivityUnitOfWork unitOfWork)
    : ClientEventApplier<ReportProgress>
{
    public override string Type => ClientEventTypes.Progress;

    protected override Task<Preparation> PrepareAsync(IncomingEvent incoming, ReportProgress e, CancellationToken ct)
        => ContentEvents.PrepareAsync(checks, enrollments, incoming, e, ct);

    protected override async Task ApplyAsync(IncomingEvent incoming, ReportProgress e, Preparation preparation, CancellationToken ct)
    {
        var version = preparation.Version!;
        if (preparation.LockEnrollments)
            await enrollments.LockOpenAsync(incoming.UserId, ct);
        var progress = ContentProgress.Of(incoming.UserId, version.ContentId);
        await progressStore.RecordProgressAsync(progress, progress.Report(e, version), ct);
        await unitOfWork.SaveChangesAsync(ct);
        await completion.EvaluateAsync(progress, version, e.OccurredAt, ct);
    }
}
