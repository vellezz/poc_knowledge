using Materials.Activity.Domain.Common;

namespace Materials.Activity.Domain.Progress;

/// <summary>
/// Stan postępu (wiersz na użytkownika i materiał) i pozycje per język. Kolejność blokad w transakcji zdarzenia jest stała:
/// najpierw wiersz pozycji języka zdarzenia, potem wiersz stanu.
/// </summary>
public interface IContentProgressRepository
{
    /// <summary>
    /// Łączy wkład zdarzenia z zapisanym stanem regułą <see cref="ProgressSnapshot.Merge"/>: jedno polecenie <c>UPDATE</c> na
    /// tabelę liczone z bieżących wartości wiersza; brak wiersza — nowy (<see cref="ProgressSnapshot.Start"/>), dopisany do
    /// zapisu jednostki pracy. Wyścig dwóch wstawień kończy się naruszeniem indeksu unikalnego (ponowienie zdarzenia).
    /// </summary>
    Task RecordProgressAsync(ContentProgress progress, ProgressEntry entry, CancellationToken ct);

    /// <summary>
    /// Przejście do <c>completed</c> jednym warunkowym <c>UPDATE</c> (nieukończony i spełniony próg czytania z
    /// <paramref name="policy"/>) po kluczu głównym wiersza; <c>true</c> tylko dla tego wywołania, które zmieniło wiersz.
    /// Quizy polityki sprawdza wywołujący wcześniej (<see cref="Quizzes.IQuizCompletionRepository.CountPassedAsync"/>).
    /// Stan musi już być zapisany w bazie.
    /// </summary>
    Task<bool> TryCompleteAsync(ContentProgress progress, CompletionPolicy policy, DateTimeOffset at, CancellationToken ct);

    /// <summary>Ile z podanych materiałów użytkownik ukończył — odczyt blokujący (czeka na niezatwierdzone ukończenia).</summary>
    Task<int> CountCompletedAsync(UserId userId, IReadOnlyCollection<Guid> contentIds, CancellationToken ct);

    /// <summary>Nieukończone materiały użytkownika — odczyt blokujący (stan zapisywany równolegle jest czekany).</summary>
    Task<IReadOnlyList<UnfinishedContent>> UnfinishedAsync(UserId userId, CancellationToken ct);
}
