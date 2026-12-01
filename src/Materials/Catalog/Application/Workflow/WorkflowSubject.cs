using Materials.Catalog.Domain.Model;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Workflow;

/// <summary>Wersja zajmowana przez przejście: jej identyfikator, rodzic (materiał albo kurs), język, stan i slug rodzica.</summary>
internal sealed record WorkflowHead(Guid Id, Guid ParentId, string Language, VersionState State, string Slug);

/// <summary>
/// Migawka wersji do publikacji: <see cref="RowVersion"/>, z którego policzono blokady i z którego zbudowano zdarzenie
/// (zajęcie przy publikacji sprawdza, że wersja nie zmieniła się od odczytu), oraz fabryka zdarzenia „opublikowano”.
/// </summary>
internal sealed record PublishSnapshot(byte[] RowVersion, Func<DateTimeOffset, object> PublishedEvent);

/// <summary>
/// Część obiegu zależna od rodzaju podmiotu (wersja materiału albo wersja kursu): odczyt wersji, blokady publikacji,
/// zapytania i zdarzenia. Transakcja przejścia, zajęcie, dziennik i outbox są wspólne — w <see cref="WorkflowService"/>.
/// </summary>
internal interface IWorkflowSubject
{
    SubjectKind Kind { get; }

    /// <summary>Wersja żywego rodzica; <c>null</c>, gdy wersji nie ma albo rodzic jest usunięty.</summary>
    Task<WorkflowHead?> FindAsync(Guid versionId, CancellationToken ct);

    /// <summary>Migawka do publikacji z uruchomionymi blokadami (kolejność guardów jest częścią kontraktu); porażka to 404 albo 409.</summary>
    Task<Result<PublishSnapshot>> PrepareToPublishAsync(WorkflowHead head, CancellationToken ct);

    /// <summary>Współdzielona blokada wiersza rodzica do końca transakcji; <c>false</c>, gdy rodzica nie ma albo jest usunięty.</summary>
    Task<bool> LockParentAsync(Guid parentId, CancellationToken ct);

    /// <summary>Inne opublikowane wersje tej samej linii (rodzic + język).</summary>
    Task<List<Guid>> PublishedPeersAsync(WorkflowHead head, CancellationToken ct);

    /// <summary>Przenosi wskazane opublikowane wersje do <c>withdrawn</c>; zwraca liczbę zmienionych wierszy.</summary>
    Task<int> WithdrawPublishedAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken ct);

    /// <summary>
    /// Zajęcie wersji: warunkowy UPDATE na identyfikatorze, oczekiwanym stanie i (gdy podany) <paramref name="rowVersion"/>;
    /// ustawia też <c>PublishedAt</c> i <c>ReviewComment</c>. Zwraca liczbę zmienionych wierszy.
    /// </summary>
    Task<int> ClaimAsync(Guid versionId, VersionState from, VersionState to, DateTimeOffset now, string? comment, byte[]? rowVersion, CancellationToken ct);

    Task<VersionState?> StateOfAsync(Guid versionId, CancellationToken ct);

    Task<(byte[] RowVersion, DateTimeOffset? PublishedAt)> ReadRowAsync(Guid versionId, CancellationToken ct);

    object WithdrawnEvent(WorkflowHead head, DateTimeOffset now);
}
