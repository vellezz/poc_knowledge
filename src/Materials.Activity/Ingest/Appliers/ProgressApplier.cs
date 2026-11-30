namespace Materials.Activity.Ingest.Appliers;

/// <summary>
/// <c>progress</c>: procent i pozycja biorą maksimum, czas się sumuje. Postęp materiału, którego użytkownik nie
/// otworzył, tworzy stan (niejawne otwarcie), ale nie emituje <c>ContentOpened</c>.
/// </summary>
internal sealed class ProgressApplier(EventChecks checks, ContentStateWriter state) : IClientEventApplier
{
    public string Type => ClientEventTypes.Progress;

    public Task<Preparation> PrepareAsync(IncomingEvent incoming, CancellationToken ct)
    {
        var e = incoming.Event;
        var valid = e.ProgressPercent is null or (>= 0 and <= 100)
                    && e.Position is null or >= 0
                    && e.TimeSpentSecDelta is null or (>= 0 and <= EventChecks.MaxTimeSpentDeltaSec);
        return valid ? checks.VersionAsync(incoming, ct) : Task.FromResult(Preparation.Ignore(IgnoreReason.InvalidValue));
    }

    public Task ApplyAsync(IncomingEvent incoming, Preparation preparation, CancellationToken ct)
    {
        var e = incoming.Event;
        return state.RecordAsync(incoming, preparation.Version!, e.ProgressPercent, e.Position, e.TimeSpentSecDelta, ct);
    }
}
