using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Progress.Events;
using Materials.Domain.Library.Quizzes;

namespace Materials.Domain.Library.Progress;

/// <summary>
/// Postęp użytkownika w materiale: jeden na użytkownika i materiał, wspólny dla języków, z najdalszą pozycją czytania w każdym
/// języku (<see cref="ReadingPosition"/>). Reguła „tylko wyższa wartość” sprawia, że powtórki i zdarzenia spóźnione są
/// bezpieczne: procent bierze maksimum, czas się sumuje, pierwsze otwarcie bierze minimum, ostatnia aktywność i czas klienta —
/// maksimum. Wersja i <see cref="MaxPosition"/> (D9) idą za najpóźniejszym (wg czasu klienta) zdarzeniem.
/// <para>
/// Ukończenie (<see cref="CompletionPolicy"/> wersji) rozstrzyga ten agregat przy każdym zdarzeniu i przy każdym nowym
/// zaliczeniu wymaganego quizu, z zaliczeń podanych przez wywołującego. Ustawia się raz, nie cofa się, a jego czas wynika z faktów:
/// późniejszy z czasu spełnienia progu czytania (<see cref="ReadingThresholdMetAt"/>) i ostatniego wymaganego zaliczenia.
/// </para>
/// </summary>
/// <remarks>
/// Zdarzenie postępu i nowe zaliczenie quizu zmieniają ten sam wiersz (<see cref="RequiredQuizzesPassed"/>), więc wersja wiersza
/// je szereguje: przegrany wykonuje się ponownie na świeżym stanie i widzi zmianę zwycięzcy.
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

    /// <summary>Postęp bez żadnego zdarzenia: pierwsze zdarzenie ustawia każdą wartość tą samą regułą co kolejne.</summary>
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

    /// <summary>Czas klienta zdarzenia, przy którym pierwszy raz spełniony był próg czytania (bez progu — pierwsze zdarzenie).</summary>
    public DateTimeOffset? ReadingThresholdMetAt { get; private set; }

    /// <summary>Ile wymaganych quizów wersji ostatniego rozstrzygnięcia użytkownik zaliczył.</summary>
    public int RequiredQuizzesPassed { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Najpóźniejszy czas klienta spośród przyjętych zdarzeń.</summary>
    public DateTimeOffset ClientUpdatedAt { get; private set; }

    public IReadOnlyList<ReadingPosition> Positions => _positions;

    /// <summary>Postęp materiału, którego użytkownik jeszcze nie ruszał (pierwsze zdarzenie ustawi wartości).</summary>
    public static ContentProgress NotStarted(UserId userId, Guid contentId) => new(ContentProgressId.New(), userId, contentId);

    /// <summary>Otwarcie materiału w wersji: bez wartości postępu, <see cref="ContentOpened"/> przy każdym otwarciu, potem warunek ukończenia.</summary>
    public Result Open(VersionFacts version, ProgressReport opening, PassedQuizzes passed)
    {
        Merge(version, opening);
        Raise(new ContentOpened(UserId, ContentId, version.VersionId, version.Language, opening.At));
        CompleteWhenSatisfied(version, passed);
        return Result.Success();
    }

    /// <summary>
    /// Zgłoszony postęp w wersji: procent, pozycja w języku wersji i przyrost czasu łączone regułą „tylko wyższa wartość”, potem
    /// warunek ukończenia. Postęp materiału, którego użytkownik nie otworzył, nie jest otwarciem — bez <see cref="ContentOpened"/>.
    /// </summary>
    public Result Report(VersionFacts version, ProgressReport report, PassedQuizzes passed)
    {
        Merge(version, report);
        CompleteWhenSatisfied(version, passed);
        return Result.Success();
    }

    /// <summary>Nowe zaliczenie quizu wymaganego przez <paramref name="version"/> (wersję najpóźniejszego zdarzenia): warunek ukończenia.</summary>
    public void NoteQuizPassed(VersionFacts version, PassedQuizzes passed) => CompleteWhenSatisfied(version, passed);

    /// <summary>
    /// Reguła łączenia. Warunki liczone są z wartości sprzed zdarzenia: „najpóźniejsze” porównuje z dotychczasową ostatnią
    /// aktywnością, a <see cref="MaxPosition"/> sprawdza dotychczasową wersję, zanim zmieni się <see cref="LastVersionId"/>.
    /// </summary>
    private void Merge(VersionFacts version, ProgressReport report)
    {
        var languagePosition = MovePosition(version.Language, report);
        var latest = LastActivityAt <= report.At;
        ProgressPercent = Math.Max(ProgressPercent, report.Percent ?? 0);
        if (latest || LastVersionId == version.VersionId) MaxPosition = languagePosition;
        TimeSpentSec += report.TimeSpentSeconds ?? 0;
        if (latest) LastVersionId = version.VersionId;
        if (report.At < FirstOpenedAt) FirstOpenedAt = report.At;
        if (LastActivityAt < report.At) LastActivityAt = report.At;
        if (ClientUpdatedAt < report.At) ClientUpdatedAt = report.At;
        if (ReadingThresholdMetAt is null && version.Completion.ReadingSatisfiedBy(ProgressPercent, TimeSpentSec)) ReadingThresholdMetAt = report.At;
    }

    /// <summary>Pozycja języka po zdarzeniu (0, gdy w tym języku jeszcze jej nie ma).</summary>
    private int MovePosition(string language, ProgressReport report)
    {
        var stored = _positions.SingleOrDefault(p => p.Language == language);
        if (report.Position is not { } position) return stored?.Position ?? 0;
        if (stored is not null) stored.MoveForwardTo(position, report.ReceivedAt);
        else _positions.Add(new ReadingPosition(UserId, ContentId, language, position, report.ReceivedAt));
        return Math.Max(stored?.Position ?? 0, position);
    }

    /// <summary>
    /// Ukończenie, gdy warunek wersji jest spełniony: jedno <see cref="ContentCompleted"/> z wersją zdarzenia i czasem z faktów.
    /// Liczba zaliczonych wymaganych quizów zapisuje się zawsze — nowe zaliczenie zmienia wiersz także wtedy, gdy nie kończy.
    /// </summary>
    private void CompleteWhenSatisfied(VersionFacts version, PassedQuizzes passed)
    {
        var policy = version.Completion;
        RequiredQuizzesPassed = passed.CountOf(policy.RequiredQuizzes);
        if (Status == UserContentStatus.Completed) return;
        if (version.ContentId != ContentId) return;
        if (ReadingThresholdMetAt is not { } readingMetAt) return;
        if (!policy.IsSatisfiedBy(ProgressPercent, TimeSpentSec, RequiredQuizzesPassed)) return;
        var completedAt = passed.LastOf(policy.RequiredQuizzes) is { } quizAt && quizAt > readingMetAt ? quizAt : readingMetAt;
        Status = UserContentStatus.Completed;
        CompletedAt = completedAt;
        Raise(new ContentCompleted(UserId, ContentId, version.VersionId, version.Language, completedAt));
    }
}
