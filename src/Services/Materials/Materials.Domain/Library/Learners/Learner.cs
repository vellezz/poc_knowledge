using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Learners;

/// <summary>
/// Wiersz szeregujący rozstrzygnięcia o ukończeniu jednego użytkownika (materiałów i kursów). Każda komenda, która może coś
/// ukończyć — zdarzenie postępu, otwarcie, zaliczenie quizu, zapis na kurs — najpierw go czyta i dotyka
/// (<see cref="Touch"/>); fakty (postęp, zaliczenia, zapisy) czyta dopiero potem. Dwie takie komendy tego samego użytkownika
/// zapisują ten wiersz, więc wersja wiersza przepuszcza jedną, a druga wykonuje się ponownie i widzi fakty pierwszej. Sam nie
/// niesie faktów — ich źródłem są postęp, zaliczenia i zapisy.
/// </summary>
public sealed class Learner : AggregateRoot<LearnerId>
{
    private Learner()
    {
    }

    private Learner(LearnerId id, UserId userId)
        : base(id) => UserId = userId;

    public UserId UserId { get; private set; }

    /// <summary>Czas serwera ostatniej komendy, która rozstrzygała o ukończeniu.</summary>
    public DateTimeOffset LastTouchedAt { get; private set; }

    /// <summary>
    /// Liczba dotknięć. Rośnie przy każdym, więc każde dotknięcie zmienia wiersz i zapisuje się z kontrolą wersji — także dwa
    /// w tej samej chwili zegara (sam czas mógłby się nie zmienić, a niezmieniony wiersz nie trafia do zapisu).
    /// </summary>
    public int TouchCount { get; private set; }

    public static Learner For(UserId userId) => new(LearnerId.New(), userId);

    /// <summary>Komenda rozstrzygająca o ukończeniu zaczyna się tutaj: zmiana wiersza szereguje ją z innymi komendami użytkownika.</summary>
    public void Touch(DateTimeOffset now)
    {
        TouchCount++;
        LastTouchedAt = now;
    }
}
