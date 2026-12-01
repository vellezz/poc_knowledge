using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Model;

namespace Materials.Catalog.Domain.Workflow;

/// <summary>
/// Wersje objęte obiegiem (materiału albo kursu). Stan obiegu zmieniają wyłącznie atomowe zajęcia (warunkowy UPDATE) —
/// reguła przejścia pochodzi z <see cref="WorkflowStep"/>; zapis szkicu zajmuje wiersz po <c>rowVersion</c> klienta,
/// a resztę zapisuje jednostka pracy.
/// </summary>
public interface IEditorialVersionRepository<TVersion, TId, in TParentId>
    where TVersion : class
    where TId : struct
    where TParentId : struct
{
    /// <summary>Migawka całej wersji (z kolekcjami); zmiany stanu tej migawki zapisują zajęcia, nie jednostka pracy.</summary>
    Task<TVersion?> FindAsync(TId id, CancellationToken ct);

    /// <summary>Cała wersja do zapisu szkicu: zmiany pól i kolekcji zapisze jednostka pracy.</summary>
    Task<TVersion?> FindForRevisionAsync(TId id, CancellationToken ct);

    /// <summary>Czy w linii (rodzic + język) jest wersja w jednym ze stanów <paramref name="states"/>.</summary>
    Task<bool> AnyInLineAsync(TParentId parentId, LanguageCode language, IReadOnlyCollection<VersionState> states, CancellationToken ct);

    Task<VersionNo?> HighestVersionNoAsync(TParentId parentId, LanguageCode language, CancellationToken ct);

    void Add(TVersion version);

    /// <summary>
    /// Zajęcie szkicu przed zapisem: warunkowy UPDATE na identyfikatorze, <paramref name="expectedRowVersion"/> klienta
    /// i stanie <c>draft</c>. Po zajęciu wiersz wersji zawsze trafia do zapisu jednostki pracy (także gdy zmieniły się
    /// tylko kolekcje), więc <c>RowVersion</c> po zapisie jest końcowy. <c>false</c>, gdy wiersz zmienił ktoś inny.
    /// </summary>
    Task<bool> TryClaimDraftAsync(TVersion version, byte[] expectedRowVersion, CancellationToken ct);

    /// <summary>
    /// Zajęcie przejścia: warunkowy UPDATE na identyfikatorze i stanie <see cref="WorkflowStep.From"/> (przy publikacji
    /// także na <c>RowVersion</c> migawki), ustawiający skutki przejścia. <c>false</c>, gdy wersja zmieniła się w międzyczasie.
    /// </summary>
    Task<bool> TryClaimTransitionAsync(TVersion version, WorkflowStep step, DateTimeOffset now, CancellationToken ct);

    Task<VersionState?> FindStateAsync(TId id, CancellationToken ct);

    /// <summary>
    /// Zdejmuje inne opublikowane wersje linii publikowanej wersji (do <c>withdrawn</c>), zanim zostanie zajęta, żeby indeks
    /// „jedna opublikowana na linię” nie był naruszony w trakcie transakcji. <c>null</c>, gdy któraś zmieniła się w międzyczasie.
    /// </summary>
    Task<IReadOnlyList<TId>?> SupersedePublishedAsync(TVersion publishing, CancellationToken ct);

    /// <summary>
    /// Zdejmuje wszystkie opublikowane wersje rodzica (do <c>withdrawn</c>) — usunięcie rodzica. <c>null</c>, gdy któraś
    /// zmieniła się w międzyczasie.
    /// </summary>
    Task<IReadOnlyList<PublishedVersion<TId>>?> WithdrawPublishedAsync(TParentId parentId, CancellationToken ct);

    Task<VersionStamp> ReadStampAsync(TId id, CancellationToken ct);

    /// <summary>Fakty o wszystkich wersjach rodzica (nieaktualność tłumaczeń).</summary>
    Task<IReadOnlyList<VersionLineFact>> LineFactsAsync(TParentId parentId, CancellationToken ct);
}
