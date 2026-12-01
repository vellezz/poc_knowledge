using Materials.Activity.Completion;
using Materials.Activity.Courses;

namespace Materials.Activity.Ingest.Appliers;

/// <summary>
/// <c>progress</c>: procent i pozycja biorą maksimum, czas się sumuje; potem sprawdzenie ukończenia w tej samej transakcji.
/// Postęp materiału, którego użytkownik nie otworzył, tworzy stan (niejawne otwarcie), ale nie emituje <c>ContentOpened</c>.
/// </summary>
internal sealed class ProgressApplier(
    ActivityDbContext db, EventChecks checks, ContentStateWriter state, EnrollmentService enrollments, CompletionEvaluator completion)
    : IClientEventApplier
{
    public string Type => ClientEventTypes.Progress;

    public Task<Preparation> PrepareAsync(IncomingEvent incoming, CancellationToken ct)
    {
        var e = incoming.Event;
        var valid = e.ProgressPercent is null or (>= 0 and <= 100)
                    && e.Position is null or >= 0
                    && e.TimeSpentSecDelta is null or (>= 0 and <= EventChecks.MaxTimeSpentDeltaSec);
        return valid
            ? ContentEvents.PrepareAsync(checks, enrollments, incoming, ct)
            : Task.FromResult(Preparation.Ignore(IgnoreReason.InvalidValue));
    }

    public async Task ApplyAsync(IncomingEvent incoming, Preparation preparation, CancellationToken ct)
    {
        var e = incoming.Event;
        var version = preparation.Version!;
        await enrollments.LockOpenAsync(incoming.UserId, preparation.LockCourses, ct);
        await state.RecordAsync(incoming, version, e.ProgressPercent, e.Position, e.TimeSpentSecDelta, ct);
        await db.SaveChangesAsync(ct);
        await completion.EvaluateAsync(incoming.UserId, version, incoming.OccurredAt, ct);
    }
}

/// <summary>Wspólne przygotowanie zdarzeń zmieniających stan materiału (otwarcie, postęp).</summary>
internal static class ContentEvents
{
    /// <summary>
    /// Sprawdzenia wersji (<see cref="EventChecks.VersionAsync"/>) i — gdy użytkownik ma otwarte zapisy na kursy — kursy
    /// zawierające materiał: ich zapisy transakcja zdarzenia zablokuje, zanim zmieni stan materiału.
    /// </summary>
    public static async Task<Preparation> PrepareAsync(EventChecks checks, EnrollmentService enrollments, IncomingEvent incoming, CancellationToken ct)
    {
        var preparation = await checks.VersionAsync(incoming, ct);
        return preparation.Version is { } version
            ? preparation with { LockCourses = await enrollments.CoursesToLockAsync(incoming.UserId, version.ContentId, ct) }
            : preparation;
    }
}
