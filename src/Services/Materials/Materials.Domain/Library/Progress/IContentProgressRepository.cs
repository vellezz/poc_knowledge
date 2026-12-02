using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Progress;

/// <summary>
/// Postęp użytkowników w materiałach. Odczyty, na których opiera się decyzja o innym agregacie (ukończenie kursu, ukończenie
/// po zaliczeniu quizu), są blokujące: zmiana zapisana, ale jeszcze niezatwierdzona przez równoległą transakcję jest czekana,
/// a nie pomijana.
/// </summary>
public interface IContentProgressRepository
{
    /// <summary>Postęp użytkownika w materiale (z pozycjami we wszystkich językach) albo <c>null</c>.</summary>
    Task<ContentProgress?> FindAsync(UserId userId, Guid contentId, CancellationToken ct);

    void Add(ContentProgress progress);

    /// <summary>Nieukończone materiały użytkownika — odczyt blokujący.</summary>
    Task<IReadOnlyList<ContentProgress>> UnfinishedOfUserAsync(UserId userId, CancellationToken ct);

    /// <summary>Ile z podanych materiałów użytkownik ukończył — odczyt blokujący.</summary>
    Task<int> CountCompletedAsync(UserId userId, IReadOnlyCollection<Guid> contentIds, CancellationToken ct);
}
