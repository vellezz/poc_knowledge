using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Model;
using Materials.Catalog.Domain.Workflow;

namespace Materials.Catalog.Domain.Contents;

/// <summary>
/// Wersje materiałów. Stan obiegu zmieniają wyłącznie atomowe zajęcia (warunkowy UPDATE) — reguła przejścia pochodzi
/// z <see cref="WorkflowStep"/>; zapis szkicu zajmuje wiersz po <c>rowVersion</c> klienta, a resztę zapisuje jednostka pracy.
/// </summary>
public interface IContentVersionRepository
{
    /// <summary>Migawka całej wersji (z kolekcjami); zmiany stanu tej migawki zapisują zajęcia, nie jednostka pracy.</summary>
    Task<ContentVersion?> FindAsync(ContentVersionId id, CancellationToken ct);

    /// <summary>Cała wersja do zapisu szkicu: zmiany pól i kolekcji zapisze jednostka pracy.</summary>
    Task<ContentVersion?> FindForRevisionAsync(ContentVersionId id, CancellationToken ct);

    /// <summary>Czy w linii (materiał + język) jest wersja w jednym ze stanów <paramref name="states"/>.</summary>
    Task<bool> AnyInLineAsync(ContentId contentId, LanguageCode language, IReadOnlyCollection<VersionState> states, CancellationToken ct);

    Task<VersionNo?> HighestVersionNoAsync(ContentId contentId, LanguageCode language, CancellationToken ct);

    void Add(ContentVersion version);

    /// <summary>
    /// Zajęcie szkicu przed zapisem: warunkowy UPDATE na identyfikatorze, <paramref name="expectedRowVersion"/> klienta
    /// i stanie <c>draft</c>. Po zajęciu wiersz wersji zawsze trafia do zapisu jednostki pracy (także gdy zmieniły się
    /// tylko kolekcje), więc <c>RowVersion</c> po zapisie jest końcowy. <c>false</c>, gdy wiersz zmienił ktoś inny.
    /// </summary>
    Task<bool> TryClaimDraftAsync(ContentVersion version, byte[] expectedRowVersion, CancellationToken ct);

    /// <summary>
    /// Zajęcie przejścia: warunkowy UPDATE na identyfikatorze i stanie <see cref="WorkflowStep.From"/> (przy publikacji
    /// także na <c>RowVersion</c> migawki), ustawiający skutki przejścia. <c>false</c>, gdy wersja zmieniła się w międzyczasie.
    /// </summary>
    Task<bool> TryClaimTransitionAsync(ContentVersion version, WorkflowStep step, DateTimeOffset now, CancellationToken ct);

    Task<VersionState?> FindStateAsync(ContentVersionId id, CancellationToken ct);

    /// <summary>
    /// Zdejmuje inne opublikowane wersje linii publikowanej wersji (do <c>withdrawn</c>), zanim zostanie zajęta, żeby indeks
    /// „jedna opublikowana na linię” nie był naruszony w trakcie transakcji. <c>null</c>, gdy któraś zmieniła się w międzyczasie.
    /// </summary>
    Task<IReadOnlyList<ContentVersionId>?> SupersedePublishedAsync(ContentVersion publishing, CancellationToken ct);

    /// <summary>
    /// Zdejmuje wszystkie opublikowane wersje materiału (do <c>withdrawn</c>) — usunięcie materiału. <c>null</c>, gdy
    /// któraś zmieniła się w międzyczasie.
    /// </summary>
    Task<IReadOnlyList<PublishedVersion<ContentVersionId>>?> WithdrawPublishedAsync(ContentId contentId, CancellationToken ct);

    Task<VersionStamp> ReadStampAsync(ContentVersionId id, CancellationToken ct);

    /// <summary>Fakty o wszystkich wersjach materiału (nieaktualność tłumaczeń).</summary>
    Task<IReadOnlyList<VersionLineFact>> LineFactsAsync(ContentId contentId, CancellationToken ct);

    /// <summary>Spośród <paramref name="contentIds"/> nieusunięte materiały z opublikowaną wersją w języku <paramref name="language"/>.</summary>
    Task<IReadOnlySet<Guid>> PublishedInAsync(IReadOnlyCollection<Guid> contentIds, LanguageCode language, CancellationToken ct);
}
