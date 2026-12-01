namespace Materials.Activity.Domain.Progress;

/// <summary>
/// Stan postępu użytkownika w materiale i reguła „tylko wyższa wartość”, według której zapis łączy kolejne zdarzenia:
/// procent bierze maksimum, czas się sumuje, pierwsze otwarcie bierze minimum, ostatnia aktywność i czas klienta — maksimum;
/// nic się nie cofa, więc powtórki i zdarzenia spóźnione są bezpieczne. Wersja i <see cref="MaxPosition"/> (D9) idą za
/// najpóźniejszym (wg czasu klienta) zdarzeniem: <see cref="MaxPosition"/> to najwyższa pozycja w języku jego wersji;
/// spóźnione zdarzenie tej samej wersji też ją odświeża (pozycja języka mogła wzrosnąć).
/// </summary>
/// <remarks>
/// Repozytorium stosuje tę regułę jednym poleceniem <c>UPDATE</c> na wiersz (bez odczytu stanu do pamięci); ta klasa jest jej
/// opisem w pamięci (testy) i daje wartości nowego wiersza (<see cref="Start"/>). Warunki są liczone z wartości sprzed zmiany.
/// </remarks>
/// <param name="Positions">Najwyższa pozycja czytania w każdym języku (osobne wiersze w bazie).</param>
public sealed record ProgressSnapshot(
    Guid LastVersionId,
    int ProgressPercent,
    int MaxPosition,
    long TimeSpentSec,
    UserContentStatus Status,
    DateTimeOffset FirstOpenedAt,
    DateTimeOffset LastActivityAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset ClientUpdatedAt,
    IReadOnlyDictionary<string, int> Positions)
{
    /// <summary>
    /// Stan po pierwszym zdarzeniu materiału; <paramref name="languagePosition"/> to pozycja w języku zdarzenia po jego
    /// zapisie (<c>null</c>: w tym języku nie ma pozycji).
    /// </summary>
    public static ProgressSnapshot Start(ProgressEntry entry, int? languagePosition)
        => new(entry.Version.VersionId, entry.PercentOrZero, languagePosition ?? 0, entry.SecondsOrZero, UserContentStatus.Started,
            entry.At, entry.At, null, entry.At,
            languagePosition is { } position ? new Dictionary<string, int> { [entry.Version.Language] = position } : new Dictionary<string, int>());

    /// <summary>Stan po pierwszym zdarzeniu, gdy w języku zdarzenia nie było jeszcze pozycji.</summary>
    public static ProgressSnapshot Start(ProgressEntry entry) => Start(entry, entry.Position?.Value);

    /// <summary>Stan po kolejnym zdarzeniu (reguła łączenia).</summary>
    public ProgressSnapshot Merge(ProgressEntry entry)
    {
        var language = entry.Version.Language;
        var positions = new Dictionary<string, int>(Positions);
        if (entry.Position is { } position)
            positions[language] = positions.TryGetValue(language, out var stored) ? Math.Max(stored, position.Value) : position.Value;
        var languagePosition = positions.GetValueOrDefault(language);

        var latest = LastActivityAt <= entry.At;
        return this with
        {
            ProgressPercent = Math.Max(ProgressPercent, entry.PercentOrZero),
            MaxPosition = latest || LastVersionId == entry.Version.VersionId ? languagePosition : MaxPosition,
            TimeSpentSec = TimeSpentSec + entry.SecondsOrZero,
            LastVersionId = latest ? entry.Version.VersionId : LastVersionId,
            FirstOpenedAt = entry.At < FirstOpenedAt ? entry.At : FirstOpenedAt,
            LastActivityAt = LastActivityAt < entry.At ? entry.At : LastActivityAt,
            ClientUpdatedAt = ClientUpdatedAt < entry.At ? entry.At : ClientUpdatedAt,
            Positions = positions,
        };
    }

    /// <summary>Przejście do ukończenia w pamięci: raz, gdy polityka jest spełniona (zapis robi to warunkowym <c>UPDATE</c>).</summary>
    public ProgressSnapshot CompleteIfSatisfied(CompletionPolicy policy, IReadOnlyCollection<Guid> completedQuizzes, DateTimeOffset at)
        => Status != UserContentStatus.Completed && policy.IsSatisfiedBy(this, completedQuizzes)
            ? this with { Status = UserContentStatus.Completed, CompletedAt = at }
            : this;
}
