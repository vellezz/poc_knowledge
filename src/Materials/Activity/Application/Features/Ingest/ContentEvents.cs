using Materials.Activity.Application.Courses;
using Materials.Activity.Domain.ClientEvents;

namespace Materials.Activity.Application.Features.Ingest;

/// <summary>Wspólne przygotowanie zdarzeń zmieniających stan materiału (otwarcie, postęp).</summary>
internal static class ContentEvents
{
    /// <summary>
    /// Sprawdzenia wersji (<see cref="EventChecks.VersionAsync"/>) i to, czy użytkownik ma otwarte zapisy na kursy:
    /// transakcja zdarzenia zablokuje je, zanim zmieni stan materiału.
    /// </summary>
    public static async Task<Preparation> PrepareAsync(
        EventChecks checks, EnrollmentService enrollments, IncomingEvent incoming, ContentVersionEvent e, CancellationToken ct)
    {
        var preparation = await checks.VersionAsync(e, incoming.Experience, ct);
        return preparation.Version is not null
            ? preparation with { LockEnrollments = await enrollments.HasOpenAsync(incoming.UserId, ct) }
            : preparation;
    }
}
