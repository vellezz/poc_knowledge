using Materials.Activity.Application.Common;
using Materials.Activity.Application.Courses;
using Materials.Activity.Application.Features.Completion;
using Materials.Activity.Domain.ClientEvents;
using Materials.Activity.Domain.Progress;

namespace Materials.Activity.Application.Features.Ingest.Appliers;

/// <summary>
/// <c>content_opened</c>: stan materiału (otwarcie), <c>ContentOpened</c> przy każdym otwarciu i sprawdzenie ukończenia
/// (np. quiz zaliczony, zanim użytkownik otworzył materiał).
/// </summary>
internal sealed class ContentOpenedApplier(
    EventChecks checks, EnrollmentService enrollments, IContentProgressRepository progressStore, ContentCompletion completion,
    IActivityUnitOfWork unitOfWork)
    : ClientEventApplier<OpenContent>
{
    public override string Type => ClientEventTypes.ContentOpened;

    protected override Task<Preparation> PrepareAsync(IncomingEvent incoming, OpenContent e, CancellationToken ct)
        => ContentEvents.PrepareAsync(checks, enrollments, incoming, e, ct);

    protected override async Task ApplyAsync(IncomingEvent incoming, OpenContent e, Preparation preparation, CancellationToken ct)
    {
        var version = preparation.Version!;
        if (preparation.LockEnrollments)
            await enrollments.LockOpenAsync(incoming.UserId, ct);
        var progress = ContentProgress.Of(incoming.UserId, version.ContentId);
        await progressStore.RecordProgressAsync(progress, progress.Open(version, e.OccurredAt), ct);
        await unitOfWork.SaveChangesAsync(ct);
        await completion.EvaluateAsync(progress, version, e.OccurredAt, ct);
    }
}
