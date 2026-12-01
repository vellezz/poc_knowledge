using Materials.Activity.Application.Completion;
using Materials.Activity.Application.Courses;
using Materials.Activity.Infrastructure.Persistence;
using Materials.Contracts;
using Materials.Shared.Outbox;

namespace Materials.Activity.Application.Ingest.Appliers;

/// <summary>
/// <c>content_opened</c>: stan materiału (otwarcie), zdarzenie <see cref="ContentOpened"/> przy każdym otwarciu i sprawdzenie
/// ukończenia (np. quiz zaliczony, zanim użytkownik otworzył materiał).
/// </summary>
internal sealed class ContentOpenedApplier(
    ActivityDbContext db, EventChecks checks, ContentStateWriter state, EnrollmentService enrollments, CompletionEvaluator completion)
    : IClientEventApplier
{
    public string Type => ClientEventTypes.ContentOpened;

    public Task<Preparation> PrepareAsync(IncomingEvent incoming, CancellationToken ct) => ContentEvents.PrepareAsync(checks, enrollments, incoming, ct);

    public async Task ApplyAsync(IncomingEvent incoming, Preparation preparation, CancellationToken ct)
    {
        var version = preparation.Version!;
        if (preparation.LockEnrollments)
            await enrollments.LockOpenAsync(incoming.UserId, ct);
        await state.RecordAsync(incoming, version, percent: null, position: null, timeSpentDelta: null, ct);
        db.AddOutbox(new ContentOpened(Guid.CreateVersion7(), incoming.OccurredAt, incoming.UserId,
            version.ContentId, version.VersionId, version.Language));
        await db.SaveChangesAsync(ct);
        await completion.EvaluateAsync(incoming.UserId, version, incoming.OccurredAt, ct);
    }
}
