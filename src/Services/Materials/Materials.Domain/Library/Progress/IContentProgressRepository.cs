using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Progress;

/// <summary>Postęp użytkowników w materiałach (zawsze z pozycjami we wszystkich językach).</summary>
public interface IContentProgressRepository
{
    /// <summary>Postęp użytkownika w materiale albo <c>null</c>.</summary>
    Task<ContentProgress?> FindAsync(UserId userId, Guid contentId, CancellationToken ct);

    /// <summary>Dodaje nowy postęp i go zwraca.</summary>
    ContentProgress Add(ContentProgress progress);

    /// <summary>Nieukończone materiały użytkownika.</summary>
    Task<IReadOnlyList<ContentProgress>> UnfinishedOfUserAsync(UserId userId, CancellationToken ct);

    /// <summary>Zapisane ukończenia użytkownika spośród <paramref name="contentIds"/> (odczyt faktów, bez śledzenia).</summary>
    Task<IReadOnlyList<CompletedContent>> CompletedAmongAsync(UserId userId, IReadOnlyCollection<Guid> contentIds, CancellationToken ct);
}
