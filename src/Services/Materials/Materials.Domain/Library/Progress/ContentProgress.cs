using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Progress.Events;
using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Progress;

/// <summary>
/// Postęp użytkownika w materiale (wspólny dla języków, z pozycjami per język). Liczniki stanu są utrzymywane wyłącznie
/// zbiorowo przez <see cref="IContentProgressRepository"/>: każde zdarzenie wnosi <see cref="ProgressEntry"/> łączony
/// regułą <see cref="ProgressSnapshot.Merge"/>, a ukończenie jest zajmowane atomowo wg <see cref="CompletionPolicy"/> —
/// równoległe zdarzenia nie gubią się nawzajem, a stanu nie trzeba czytać do pamięci. Korzeń niesie tożsamość, buduje
/// wkład zdarzeń i odnotowuje to, co zaszło (zdarzenia domenowe).
/// </summary>
public sealed class ContentProgress : AggregateRoot<ContentProgressKey>
{
    private bool _completionRecorded;

    private ContentProgress(ContentProgressKey key)
        : base(key)
    {
    }

    public UserId UserId => Id.UserId;

    public Guid ContentId => Id.ContentId;

    public static ContentProgress Of(UserId userId, Guid contentId) => new(new ContentProgressKey(userId, contentId));

    /// <summary>Otwarcie materiału w wersji: wkład bez wartości (stan, czasy) i <see cref="ContentOpened"/> przy każdym otwarciu.</summary>
    public ProgressEntry Open(VersionFacts version, DateTimeOffset at)
    {
        EnsureThisContent(version);
        Raise(new ContentOpened(UserId, ContentId, version.VersionId, version.Language, at));
        return new ProgressEntry(version, at, null, null, null);
    }

    /// <summary>
    /// Zgłoszony postęp: wkład z procentem, pozycją i czasem. Postęp materiału, którego użytkownik nie otworzył, tworzy stan
    /// (niejawne otwarcie), ale nie jest otwarciem — bez <see cref="ContentOpened"/>.
    /// </summary>
    public ProgressEntry Report(ReportProgress progress, VersionFacts version)
    {
        EnsureThisContent(version);
        return new ProgressEntry(version, progress.OccurredAt, progress.Percent, progress.Position, progress.TimeSpent);
    }

    /// <summary>
    /// Odnotowuje ukończenie, które zapis właśnie zajął (przejście do <c>completed</c> zmieniło wiersz): dokładnie jedno
    /// <see cref="ContentCompleted"/> na przejście, z wersją i czasem zdarzenia, które je spowodowało.
    /// </summary>
    public void RecordCompletion(VersionFacts version, DateTimeOffset at)
    {
        EnsureThisContent(version);
        if (_completionRecorded)
            throw new InvalidOperationException("Ukończenie materiału zostało już odnotowane.");
        _completionRecorded = true;
        Raise(new ContentCompleted(UserId, ContentId, version.VersionId, version.Language, at));
    }

    private void EnsureThisContent(VersionFacts version)
    {
        if (version.ContentId != ContentId)
            throw new InvalidOperationException($"Wersja {version.VersionId} nie należy do materiału {ContentId}.");
    }
}
