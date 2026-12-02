using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Progress.Events;
using static Materials.Domain.Tests.Library.ActivitySamples;

namespace Materials.Domain.Tests.Library.Progress;

/// <summary>Postęp w materiale: reguła „tylko wyższa wartość”, D9 dla pozycji, zdarzenia i ukończenie raz.</summary>
public class ContentProgressTests
{
    private static readonly VersionFacts Pl = Version("pl");
    private static readonly VersionFacts En = Version("en");

    private static ProgressReport Report(DateTimeOffset at, int? percent = null, int? position = null, int? seconds = null)
        => new(at, percent, position, seconds);

    [Fact]
    public void The_first_report_starts_the_progress_without_an_opening()
    {
        var progress = ContentProgress.StartWithReport(User, Pl, Report(T0, percent: 30, position: 120, seconds: 15));

        (progress.LastVersionId, progress.ProgressPercent, progress.MaxPosition, progress.TimeSpentSec, progress.Status)
            .Should().Be((Pl.VersionId, 30, 120, 15L, UserContentStatus.Started));
        (progress.FirstOpenedAt, progress.LastActivityAt, progress.ClientUpdatedAt, progress.CompletedAt).Should().Be((T0, T0, T0, (DateTimeOffset?)null));
        progress.Positions.Select(p => (p.Language, p.Position)).Should().Equal(("pl", 120));
        progress.DomainEvents.Should().Equal(new ProgressRecorded(User, ContentId, Pl.VersionId, T0));
    }

    [Fact]
    public void Opening_raises_ContentOpened_every_time_with_the_version_language()
    {
        var progress = ContentProgress.StartWithOpening(User, En, T0);
        progress.Open(En, T0.AddMinutes(1)).IsSuccess.Should().BeTrue();

        progress.DomainEvents.Should().Equal(
            new ContentOpened(User, ContentId, En.VersionId, "en", T0),
            new ProgressRecorded(User, ContentId, En.VersionId, T0),
            new ContentOpened(User, ContentId, En.VersionId, "en", T0.AddMinutes(1)),
            new ProgressRecorded(User, ContentId, En.VersionId, T0.AddMinutes(1)));
        (progress.ProgressPercent, progress.TimeSpentSec, progress.MaxPosition).Should().Be((0, 0L, 0));
        (progress.FirstOpenedAt, progress.LastActivityAt).Should().Be((T0, T0.AddMinutes(1)));
    }

    [Fact]
    public void Percent_never_goes_back_and_time_adds_up()
    {
        var progress = ContentProgress.StartWithReport(User, Pl, Report(T0, percent: 60, seconds: 10));
        progress.Report(Pl, Report(T0.AddMinutes(1), percent: 20, seconds: 5));
        progress.Report(Pl, Report(T0.AddMinutes(2), seconds: 7));

        progress.ProgressPercent.Should().Be(60);
        progress.TimeSpentSec.Should().Be(22);
    }

    [Fact]
    public void A_late_event_moves_first_opened_back_but_not_last_activity()
    {
        var progress = ContentProgress.StartWithOpening(User, Pl, T0);
        progress.Report(Pl, Report(T0.AddMinutes(-10), percent: 5));

        progress.FirstOpenedAt.Should().Be(T0.AddMinutes(-10));
        progress.LastActivityAt.Should().Be(T0);
        progress.ClientUpdatedAt.Should().Be(T0);
        progress.ProgressPercent.Should().Be(5);
    }

    [Fact]
    public void The_version_and_max_position_follow_the_latest_event_language()
    {
        var progress = ContentProgress.StartWithReport(User, Pl, Report(T0, position: 500));
        progress.Report(En, Report(T0.AddMinutes(1), position: 40));

        progress.LastVersionId.Should().Be(En.VersionId);
        progress.MaxPosition.Should().Be(40, "D9: pozycja w języku najpóźniejszego zdarzenia, nie maksimum ze wszystkich języków");

        progress.Report(Pl, Report(T0.AddMinutes(-5), position: 900));
        progress.LastVersionId.Should().Be(En.VersionId, "spóźnione zdarzenie innej wersji nie zmienia wersji");
        progress.MaxPosition.Should().Be(40);
        progress.Positions.Single(p => p.Language == "pl").Position.Should().Be(900, "pozycja języka i tak bierze maksimum");
    }

    [Fact]
    public void A_late_event_of_the_latest_version_refreshes_max_position()
    {
        var progress = ContentProgress.StartWithReport(User, Pl, Report(T0.AddMinutes(5), position: 100));
        progress.Report(Pl, Report(T0, position: 300));

        progress.MaxPosition.Should().Be(300);
        progress.LastActivityAt.Should().Be(T0.AddMinutes(5));
    }

    [Fact]
    public void An_event_without_a_position_takes_the_stored_position_of_its_language()
    {
        var progress = ContentProgress.StartWithReport(User, Pl, Report(T0, position: 70));
        progress.Report(En, Report(T0.AddMinutes(1), percent: 50));
        progress.MaxPosition.Should().Be(0, "w języku en nie ma jeszcze pozycji");

        progress.Report(Pl, Report(T0.AddMinutes(2), seconds: 3));
        progress.MaxPosition.Should().Be(70);
    }

    [Fact]
    public void A_position_never_goes_back_in_its_language()
    {
        var progress = ContentProgress.StartWithReport(User, Pl, Report(T0, position: 300));
        progress.Report(Pl, Report(T0.AddMinutes(1), position: 10));

        progress.MaxPosition.Should().Be(300);
        progress.Positions.Should().ContainSingle().Which.Position.Should().Be(300);
    }

    [Fact]
    public void Completion_happens_once_when_the_condition_is_met_with_the_version_and_time_given()
    {
        var version = Version(percent: 80, minSec: null);
        var progress = ContentProgress.StartWithReport(User, version, Report(T0, percent: 50));
        progress.ClearDomainEvents();

        progress.CompleteWhenSatisfied(version, 0, T0);
        progress.Status.Should().Be(UserContentStatus.Started);

        progress.Report(version, Report(T0.AddMinutes(1), percent: 90));
        progress.ClearDomainEvents();
        progress.CompleteWhenSatisfied(version, 0, T0.AddMinutes(1));
        progress.CompleteWhenSatisfied(version, 0, T0.AddMinutes(5));

        (progress.Status, progress.CompletedAt).Should().Be((UserContentStatus.Completed, (DateTimeOffset?)T0.AddMinutes(1)));
        progress.DomainEvents.Should().Equal(new ContentCompleted(User, ContentId, version.VersionId, "pl", T0.AddMinutes(1)));
    }

    [Fact]
    public void A_required_quiz_holds_the_completion_until_it_is_passed()
    {
        var version = Version(percent: null, minSec: null, quizzes: [Guid.NewGuid()]);
        var progress = ContentProgress.StartWithOpening(User, version, T0);

        progress.CompleteWhenSatisfied(version, 0, T0);
        progress.Status.Should().Be(UserContentStatus.Started);
        progress.CompleteWhenSatisfied(version, 1, T0.AddMinutes(2));
        progress.CompletedAt.Should().Be(T0.AddMinutes(2));
    }

    [Fact]
    public void Facts_of_another_content_never_complete_it()
    {
        var progress = ContentProgress.StartWithReport(User, Version(percent: 10), Report(T0, percent: 100, seconds: 100));

        progress.CompleteWhenSatisfied(new VersionFacts(Guid.NewGuid(), Guid.NewGuid(), "pl", 10, null, [], ["mental"]), 0, T0);

        progress.Status.Should().Be(UserContentStatus.Started);
    }
}
