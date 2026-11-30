using Materials.Contracts;
using Materials.Shared.Outbox;

namespace Materials.Activity.Ingest.Appliers;

/// <summary><c>content_opened</c>: stan materiału (otwarcie) i zdarzenie <see cref="ContentOpened"/> przy każdym otwarciu.</summary>
internal sealed class ContentOpenedApplier(ActivityDbContext db, EventChecks checks, ContentStateWriter state) : IClientEventApplier
{
    public string Type => ClientEventTypes.ContentOpened;

    public Task<Preparation> PrepareAsync(IncomingEvent incoming, CancellationToken ct) => checks.VersionAsync(incoming, ct);

    public async Task ApplyAsync(IncomingEvent incoming, Preparation preparation, CancellationToken ct)
    {
        var version = preparation.Version!;
        await state.RecordAsync(incoming, version, percent: null, position: null, timeSpentDelta: null, ct);
        db.AddOutbox(new ContentOpened(Guid.CreateVersion7(), incoming.OccurredAt, incoming.UserId,
            version.ContentId, version.VersionId, version.Language));
    }
}
