using Materials.Activity.Domain.Common;

namespace Materials.Activity.Domain.Quizzes;

public interface IQuizCompletionRepository
{
    /// <summary>
    /// Zapis zaliczenia: istniejący wiersz dostaje najwcześniejszy czas (<see cref="QuizCompletion.Earliest"/>, jedno
    /// <c>UPDATE</c>); brak wiersza — nowy, dopisany do zapisu jednostki pracy (wyścig wstawień rozstrzyga indeks unikalny).
    /// </summary>
    Task RecordAsync(QuizCompletion completion, CancellationToken ct);

    /// <summary>
    /// Ile z podanych quizów użytkownik zaliczył — odczyt blokujący: zaliczenie zatwierdzane równolegle jest czekane, nie pomijane.
    /// </summary>
    Task<int> CountPassedAsync(UserId userId, IReadOnlyCollection<Guid> quizIds, CancellationToken ct);
}
