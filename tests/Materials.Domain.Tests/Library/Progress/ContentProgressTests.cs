using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Progress.Events;
using Materials.Domain.Library.Quizzes;
using static Materials.Domain.Tests.Library.ActivitySamples;

namespace Materials.Domain.Tests.Library.Progress;

public class ContentProgressTests
{
    private static readonly VersionFacts Pl = Version("pl");
    private static readonly VersionFacts En = Version("en");
    private static readonly DateTimeOffset Server = T0.AddDays(1);
    private static readonly PassedQuizzes NoQuizzes = PassedQuizzes.Of([]);

    private static ProgressReport Report(DateTimeOffset at, int? percent = null, int? position = null, int? seconds = null)
        => ProgressReport.Create(at, Server, percent, position, seconds).Ok();

    [Fact]
    public void A_report_accepts_missing_values_and_the_boundaries()
    {
        ProgressReport.Create(T0, Server, null, null, null).IsSuccess.Should().BeTrue();
        ProgressReport.Create(T0, Server, 0, 0, 0).IsSuccess.Should().BeTrue();
        ProgressReport.Create(T0, Server, 100, int.MaxValue, 86_400).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(-1, null, null)]
    [InlineData(101, null, null)]
    [InlineData(null, -1, null)]
    [InlineData(null, null, -1)]
    [InlineData(null, null, 86_401)]
    public void A_report_rejects_values_out_of_range(int? percent, int? position, int? seconds)
        => ProgressReport.Create(T0, Server, percent, position, seconds).Failure!.Code.Should().Be("validation_failed");

    private static ContentProgress Started(VersionFacts version, ProgressReport report)
    {
        var progress = ContentProgress.NotStarted(User, ContentId);
        progress.Report(version, report, NoQuizzes);
        return progress;
    }

    private static PassedQuizzes Passed(params (Guid Quiz, DateTimeOffset At)[] quizzes)
        => PassedQuizzes.Of([.. quizzes.Select(q => QuizCompletion.Record(User, q.Quiz, q.At))]);

    [Fact]
    public void The_first_report_sets_every_value_without_an_opening()
    {
        var progress = Started(Pl, Report(T0, percent: 30, position: 120, seconds: 15));

        (progress.LastVersionId, progress.ProgressPercent, progress.MaxPosition, progress.TimeSpentSec, progress.Status)
            .Should().Be((Pl.VersionId, 30, 120, 15L, UserContentStatus.Started));
        (progress.FirstOpenedAt, progress.LastActivityAt, progress.ClientUpdatedAt, progress.CompletedAt).Should().Be((T0, T0, T0, (DateTimeOffset?)null));
        progress.Positions.Select(p => (p.Language, p.Position, p.UpdatedAt)).Should().Equal((Lang("pl"), 120, Server));
        progress.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Opening_raises_ContentOpened_every_time_with_the_version_language()
    {
        var progress = ContentProgress.NotStarted(User, ContentId);
        progress.Open(En, ProgressReport.Opening(T0, Server), NoQuizzes).IsSuccess.Should().BeTrue();
        progress.Open(En, ProgressReport.Opening(T0.AddMinutes(1), Server), NoQuizzes);

        progress.DomainEvents.Should().Equal(
            new ContentOpened(User, ContentId, En.VersionId, Lang("en"), T0),
            new ContentOpened(User, ContentId, En.VersionId, Lang("en"), T0.AddMinutes(1)));
        (progress.ProgressPercent, progress.TimeSpentSec, progress.MaxPosition).Should().Be((0, 0L, 0));
        (progress.FirstOpenedAt, progress.LastActivityAt).Should().Be((T0, T0.AddMinutes(1)));
    }

    [Fact]
    public void Percent_never_goes_back_and_time_adds_up()
    {
        var progress = Started(Pl, Report(T0, percent: 60, seconds: 10));
        progress.Report(Pl, Report(T0.AddMinutes(1), percent: 20, seconds: 5), NoQuizzes);
        progress.Report(Pl, Report(T0.AddMinutes(2), seconds: 7), NoQuizzes);

        progress.ProgressPercent.Should().Be(60);
        progress.TimeSpentSec.Should().Be(22);
    }

    [Fact]
    public void A_late_event_moves_first_opened_back_but_not_last_activity()
    {
        var progress = Started(Pl, Report(T0));
        progress.Report(Pl, Report(T0.AddMinutes(-10), percent: 5), NoQuizzes);

        progress.FirstOpenedAt.Should().Be(T0.AddMinutes(-10));
        progress.LastActivityAt.Should().Be(T0);
        progress.ClientUpdatedAt.Should().Be(T0);
        progress.ProgressPercent.Should().Be(5);
    }

    [Fact]
    public void The_version_and_max_position_follow_the_latest_event_language()
    {
        var progress = Started(Pl, Report(T0, position: 500));
        progress.Report(En, Report(T0.AddMinutes(1), position: 40), NoQuizzes);

        progress.LastVersionId.Should().Be(En.VersionId);
        progress.MaxPosition.Should().Be(40, "D9: pozycja w języku najpóźniejszego zdarzenia, nie maksimum ze wszystkich języków");

        progress.Report(Pl, Report(T0.AddMinutes(-5), position: 900), NoQuizzes);
        progress.LastVersionId.Should().Be(En.VersionId, "spóźnione zdarzenie innej wersji nie zmienia wersji");
        progress.MaxPosition.Should().Be(40);
        progress.Positions.Single(p => p.Language == Lang("pl")).Position.Should().Be(900, "pozycja języka i tak bierze maksimum");
    }

    [Fact]
    public void A_late_event_of_the_latest_version_refreshes_max_position()
    {
        var progress = Started(Pl, Report(T0.AddMinutes(5), position: 100));
        progress.Report(Pl, Report(T0, position: 300), NoQuizzes);

        progress.MaxPosition.Should().Be(300);
        progress.LastActivityAt.Should().Be(T0.AddMinutes(5));
    }

    [Fact]
    public void An_event_without_a_position_takes_the_stored_position_of_its_language()
    {
        var progress = Started(Pl, Report(T0, position: 70));
        progress.Report(En, Report(T0.AddMinutes(1), percent: 50), NoQuizzes);
        progress.MaxPosition.Should().Be(0, "w języku en nie ma jeszcze pozycji");

        progress.Report(Pl, Report(T0.AddMinutes(2), seconds: 3), NoQuizzes);
        progress.MaxPosition.Should().Be(70);
    }

    [Fact]
    public void A_position_never_goes_back_in_its_language()
    {
        var progress = Started(Pl, Report(T0, position: 300));
        progress.Report(Pl, Report(T0.AddMinutes(1), position: 10), NoQuizzes);

        progress.MaxPosition.Should().Be(300);
        progress.Positions.Should().ContainSingle().Which.Position.Should().Be(300);
    }

    [Fact]
    public void The_reading_threshold_completes_once_at_the_time_of_the_event_that_met_it()
    {
        var version = Version(percent: 80, minSec: null);
        var progress = Started(version, Report(T0, percent: 50));
        progress.Status.Should().Be(UserContentStatus.Started);

        progress.Report(version, Report(T0.AddMinutes(1), percent: 90), NoQuizzes);
        progress.Report(version, Report(T0.AddMinutes(5), percent: 100), NoQuizzes);

        (progress.Status, progress.CompletedAt, progress.ReadingThresholdMetAt).Should().Be((UserContentStatus.Completed, (DateTimeOffset?)T0.AddMinutes(1), (DateTimeOffset?)T0.AddMinutes(1)));
        progress.DomainEvents.OfType<ContentCompleted>().Should().Equal(new ContentCompleted(User, ContentId, version.VersionId, Lang("pl"), T0.AddMinutes(1)));
    }

    [Fact]
    public void Completion_waits_for_every_required_quiz_and_takes_the_later_of_threshold_and_last_quiz()
    {
        var (quiz1, quiz2) = (Guid.NewGuid(), Guid.NewGuid());
        var version = Version(percent: 80, minSec: null, quizzes: [quiz1, quiz2]);
        var progress = Started(version, Report(T0, percent: 90));

        progress.NoteQuizPassed(version, Passed((quiz1, T0.AddMinutes(3)), (Guid.NewGuid(), T0.AddMinutes(4))));
        progress.Status.Should().Be(UserContentStatus.Started, "quiz spoza wymaganych się nie liczy");

        progress.NoteQuizPassed(version, Passed((quiz1, T0.AddMinutes(3)), (quiz2, T0.AddMinutes(2))));

        progress.CompletedAt.Should().Be(T0.AddMinutes(3));
    }

    [Fact]
    public void A_quiz_passed_before_the_first_event_completes_on_that_event_at_its_time()
    {
        var quiz = Guid.NewGuid();
        var version = Version(percent: null, minSec: null, quizzes: [quiz]);
        var progress = ContentProgress.NotStarted(User, ContentId);

        progress.Open(version, ProgressReport.Opening(T0.AddMinutes(1), Server), Passed((quiz, T0)));

        progress.CompletedAt.Should().Be(T0.AddMinutes(1));
    }

    [Fact]
    public void A_version_without_any_condition_never_completes_and_facts_of_another_content_never_complete_it()
    {
        Started(Version(percent: null, minSec: null), Report(T0, percent: 100)).Status.Should().Be(UserContentStatus.Started);

        var progress = Started(Version(percent: 10), Report(T0, percent: 100, seconds: 100));
        progress.Status.Should().Be(UserContentStatus.Completed);
        var other = ContentProgress.NotStarted(User, Guid.NewGuid());
        other.Report(new VersionFacts(ContentId, Guid.NewGuid(), Lang("pl"), 10, null, [], [Exp("mental")]), Report(T0, percent: 100), NoQuizzes);
        other.Status.Should().Be(UserContentStatus.Started);
    }
}
