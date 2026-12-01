using Materials.Activity.Application.Ports;

namespace Materials.Activity.Application.Ingest;

/// <summary>
/// Obsługa jednego typu zdarzenia klienta w dwóch krokach: <see cref="PrepareAsync"/> sprawdza wartości i fakty
/// z Katalogu (bez zapisu, poza transakcją), <see cref="ApplyAsync"/> zmienia dane w transakcji zdarzenia.
/// </summary>
internal interface IClientEventApplier
{
    string Type { get; }

    Task<Preparation> PrepareAsync(IncomingEvent incoming, CancellationToken ct);

    /// <summary>
    /// Zmiany wykonane od razu (<c>ExecuteUpdate</c>/<c>ExecuteDelete</c>) albo dodane do kontekstu (wstawienia, outbox),
    /// które zapisuje <see cref="ClientEventProcessor"/>. Może być wołane ponownie po wycofaniu transakcji (konflikt).
    /// </summary>
    Task ApplyAsync(IncomingEvent incoming, Preparation preparation, CancellationToken ct);
}

/// <param name="OccurredAt">Czas klienta w UTC, przycięty do czasu serwera.</param>
/// <param name="ReceivedAt">Czas serwera przyjęcia partii.</param>
internal sealed record IncomingEvent(string UserId, string Experience, ClientEvent Event, DateTimeOffset OccurredAt, DateTimeOffset ReceivedAt);

/// <summary>
/// Wynik sprawdzenia: powód pominięcia albo gotowość — z faktami wersji materiału albo kursu, gdy typ ich potrzebuje,
/// oraz tym, czy zdarzenie blokuje otwarte zapisy użytkownika na początku transakcji (<see cref="LockEnrollments"/>).
/// </summary>
internal sealed record Preparation(string? IgnoredReason, VersionFacts? Version = null, CourseFacts? Course = null)
{
    public static readonly Preparation Ready = new((string?)null);

    /// <summary>Użytkownik ma otwarte zapisy na kursy: transakcja blokuje je wszystkie, zanim zmieni stan materiału.</summary>
    public bool LockEnrollments { get; init; }

    public static Preparation Ignore(string reason) => new(reason);

    public static Preparation For(VersionFacts version) => new(null, version);

    public static Preparation For(CourseFacts course) => new(null, Course: course);
}
