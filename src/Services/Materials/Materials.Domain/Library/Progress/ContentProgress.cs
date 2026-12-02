using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Progress.Events;

namespace Materials.Domain.Library.Progress;

/// <summary>
/// Postęp użytkownika w materiale: jeden na użytkownika i materiał, wspólny dla języków, z najdalszą pozycją czytania w każdym
/// języku (<see cref="ReadingPosition"/>). Reguła „tylko wyższa wartość” sprawia, że powtórki i zdarzenia spóźnione są
/// bezpieczne: procent bierze maksimum, czas się sumuje, pierwsze otwarcie bierze minimum, ostatnia aktywność i czas klienta —
/// maksimum. Wersja i <see cref="MaxPosition"/> (D9) idą za najpóźniejszym (wg czasu klienta) zdarzeniem:
/// <see cref="MaxPosition"/> to pozycja w języku jego wersji; spóźnione zdarzenie tej samej wersji też ją odświeża.
/// Ukończenie (<see cref="CompletionPolicy"/>) ustawia się raz i się nie cofa.
/// </summary>
/// <remarks>
/// Równoległe zdarzenia rozstrzyga współbieżność optymistyczna: zapis ze starą wersją wiersza przegrywa i jest wykonywany
/// ponownie na świeżym stanie, a dwa pierwsze zdarzenia materiału — indeks unikalny (użytkownik, materiał).
/// </remarks>
public sealed class ContentProgress : AggregateRoot<ContentProgressId>
{
    /// <summary>Najwyższy procent postępu czytania.</summary>
    public const int MaxPercent = 100;

    /// <summary>Najwyższy przyrost czasu czytania jednego zdarzenia (doba).</summary>
    public const int MaxSecondsPerReport = 86_400;

    private readonly List<ReadingPosition> _positions = [];

    private ContentProgress()
    {
    }

    /// <summary>Postęp bez żadnego zdarzenia: pierwsze zgłoszenie ustawia każdą wartość tą samą regułą co kolejne.</summary>
    private ContentProgress(ContentProgressId id, UserId userId, Guid contentId)
        : base(id)
    {
        UserId = userId;
        ContentId = contentId;
        Status = UserContentStatus.Started;
        FirstOpenedAt = DateTimeOffset.MaxValue;
        LastActivityAt = DateTimeOffset.MinValue;
        ClientUpdatedAt = DateTimeOffset.MinValue;
    }

    public UserId UserId { get; private set; }

    public Guid ContentId { get; private set; }

    /// <summary>Wersja z najpóźniejszego (wg czasu klienta) przyjętego zdarzenia.</summary>
    public Guid LastVersionId { get; private set; }

    public int ProgressPercent { get; private set; }

    /// <summary>Najdalsza pozycja w języku <see cref="LastVersionId"/>.</summary>
    public int MaxPosition { get; private set; }

    /// <summary>Suma czasu czytania ze wszystkich języków.</summary>
    public long TimeSpentSec { get; private set; }

    public UserContentStatus Status { get; private set; }

    public DateTimeOffset FirstOpenedAt { get; private set; }

    public DateTimeOffset LastActivityAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Najpóźniejszy czas klienta spośród przyjętych zdarzeń.</summary>
    public DateTimeOffset ClientUpdatedAt { get; private set; }

    public IReadOnlyList<ReadingPosition> Positions => _positions;

    /// <summary>Pierwsze otwarcie materiału: postęp, <see cref="ContentOpened"/> i sprawdzenie ukończenia.</summary>
    public static ContentProgress StartWithOpening(UserId userId, VersionFacts version, DateTimeOffset at)
    {
        var progress = new ContentProgress(ContentProgressId.New(), userId, version.ContentId);
        progress.RecordOpening(version, at);
        return progress;
    }

    /// <summary>
    /// Pierwszy zgłoszony postęp materiału, którego użytkownik nie otworzył: tworzy postęp (niejawne otwarcie), ale nie jest
    /// otwarciem — bez <see cref="ContentOpened"/>.
    /// </summary>
    public static ContentProgress StartWithReport(UserId userId, VersionFacts version, ProgressReport report)
    {
        var progress = new ContentProgress(ContentProgressId.New(), userId, version.ContentId);
        progress.RecordReport(version, report);
        return progress;
    }

    /// <summary>Otwarcie materiału w wersji: bez wartości postępu, z <see cref="ContentOpened"/> przy każdym otwarciu.</summary>
    public Result Open(VersionFacts version, DateTimeOffset at)
    {
        RecordOpening(version, at);
        return Result.Success();
    }

    /// <summary>Zgłoszony postęp w wersji: procent, pozycja w języku wersji i przyrost czasu łączone regułą „tylko wyższa wartość”.</summary>
    public Result Report(VersionFacts version, ProgressReport report)
    {
        RecordReport(version, report);
        return Result.Success();
    }

    /// <summary>
    /// Ukończenie wg warunku wersji, gdy jest spełniony (<paramref name="passedRequiredQuizzes"/>: ile wymaganych quizów
    /// użytkownik zaliczył): jedno <see cref="ContentCompleted"/> z wersją i czasem zdarzenia, które je spowodowało.
    /// Ukończony postęp i niespełniony warunek niczego nie zmieniają.
    /// </summary>
    public void CompleteWhenSatisfied(VersionFacts version, int passedRequiredQuizzes, DateTimeOffset at)
    {
        if (Status == UserContentStatus.Completed) return;
        if (version.ContentId != ContentId) return;
        if (!version.Completion.IsSatisfiedBy(ProgressPercent, TimeSpentSec, passedRequiredQuizzes)) return;
        Status = UserContentStatus.Completed;
        CompletedAt = at;
        Raise(new ContentCompleted(UserId, ContentId, version.VersionId, version.Language, at));
    }

    private void RecordOpening(VersionFacts version, DateTimeOffset at)
    {
        Merge(version, ProgressReport.OpenedAt(at));
        Raise(new ContentOpened(UserId, ContentId, version.VersionId, version.Language, at));
        Raise(new ProgressRecorded(UserId, ContentId, version.VersionId, at));
    }

    private void RecordReport(VersionFacts version, ProgressReport report)
    {
        Merge(version, report);
        Raise(new ProgressRecorded(UserId, ContentId, version.VersionId, report.At));
    }

    /// <summary>
    /// Reguła łączenia. Warunki liczone są z wartości sprzed zdarzenia: „najpóźniejsze” porównuje z dotychczasową ostatnią
    /// aktywnością, a <see cref="MaxPosition"/> sprawdza dotychczasową wersję, zanim zmieni się <see cref="LastVersionId"/>.
    /// </summary>
    private void Merge(VersionFacts version, ProgressReport report)
    {
        var languagePosition = MovePosition(version.Language, report.Position, report.At);
        var latest = LastActivityAt <= report.At;
        ProgressPercent = Math.Max(ProgressPercent, report.Percent ?? 0);
        if (latest || LastVersionId == version.VersionId) MaxPosition = languagePosition;
        TimeSpentSec += report.TimeSpentSeconds ?? 0;
        if (latest) LastVersionId = version.VersionId;
        if (report.At < FirstOpenedAt) FirstOpenedAt = report.At;
        if (LastActivityAt < report.At) LastActivityAt = report.At;
        if (ClientUpdatedAt < report.At) ClientUpdatedAt = report.At;
    }

    /// <summary>Pozycja języka po zdarzeniu (0, gdy w tym języku jeszcze jej nie ma).</summary>
    private int MovePosition(string language, int? reported, DateTimeOffset at)
    {
        var stored = _positions.SingleOrDefault(p => p.Language == language);
        if (reported is not { } position) return stored?.Position ?? 0;
        if (stored is not null) stored.MoveForwardTo(position, at);
        else _positions.Add(new ReadingPosition(UserId, ContentId, language, position, at));
        return Math.Max(stored?.Position ?? 0, position);
    }
}
