namespace Materials.Activity.Application.Features.Ingest;

/// <summary>
/// Obsługa jednego typu zdarzenia klienta w dwóch krokach: <see cref="PrepareAsync"/> sprawdza zdarzenie wobec faktów
/// z Katalogu i stanu użytkownika (bez zapisu, poza transakcją), <see cref="ApplyAsync"/> zmienia dane w transakcji zdarzenia.
/// </summary>
internal interface IClientEventApplier
{
    string Type { get; }

    Task<Preparation> PrepareAsync(IncomingEvent incoming, CancellationToken ct);

    /// <summary>
    /// Zmiany wykonane od razu przez repozytoria (operacje zbiorowe) albo dopisane do zapisu jednostki pracy (wstawienia,
    /// zdarzenia domenowe), który wykonuje <see cref="ClientEventProcessor"/>. Może być wołane ponownie po wycofaniu
    /// transakcji (konflikt).
    /// </summary>
    Task ApplyAsync(IncomingEvent incoming, Preparation preparation, CancellationToken ct);
}
