using Materials.Activity.Domain.Progress;
using static Materials.Tests.Domain.Activity.ActivitySamples;

namespace Materials.Tests.Domain.Activity.Progress;

/// <summary>Reguła łączenia zdarzeń w stanie postępu: nic się nie cofa, czas się sumuje, D9 dla pozycji.</summary>
public class ProgressSnapshotTests
{
    private static readonly Materials.Activity.Domain.CatalogView.VersionFacts Pl = Version("pl");
    private static readonly Materials.Activity.Domain.CatalogView.VersionFacts En = Version("en");

    [Fact]
    public void The_first_event_starts_the_state()
    {
        var state = ProgressSnapshot.Start(Entry(Pl, T0, percent: 30, position: 120, seconds: 15));

        (state.LastVersionId, state.ProgressPercent, state.MaxPosition, state.TimeSpentSec, state.Status)
            .Should().Be((Pl.VersionId, 30, 120, 15L, UserContentStatus.Started));
        (state.FirstOpenedAt, state.LastActivityAt, state.ClientUpdatedAt, state.CompletedAt).Should().Be((T0, T0, T0, (DateTimeOffset?)null));
    }

    [Fact]
    public void A_new_state_takes_the_stored_position_of_the_event_language()
        => ProgressSnapshot.Start(Entry(Pl, T0), languagePosition: 80).MaxPosition.Should().Be(80);

    [Fact]
    public void Percent_never_goes_back_and_time_adds_up()
    {
        var state = ProgressSnapshot.Start(Entry(Pl, T0, percent: 60, seconds: 10))
            .Merge(Entry(Pl, T0.AddMinutes(1), percent: 20, seconds: 5))
            .Merge(Entry(Pl, T0.AddMinutes(2), seconds: 7));

        state.ProgressPercent.Should().Be(60);
        state.TimeSpentSec.Should().Be(22);
    }

    [Fact]
    public void A_late_event_moves_first_opened_back_but_not_last_activity()
    {
        var state = ProgressSnapshot.Start(Entry(Pl, T0)).Merge(Entry(Pl, T0.AddMinutes(-10), percent: 5));

        state.FirstOpenedAt.Should().Be(T0.AddMinutes(-10));
        state.LastActivityAt.Should().Be(T0);
        state.ClientUpdatedAt.Should().Be(T0);
        state.ProgressPercent.Should().Be(5);
    }

    [Fact]
    public void The_version_and_max_position_follow_the_latest_event_language()
    {
        var state = ProgressSnapshot.Start(Entry(Pl, T0, position: 500))
            .Merge(Entry(En, T0.AddMinutes(1), position: 40));

        state.LastVersionId.Should().Be(En.VersionId);
        state.MaxPosition.Should().Be(40, "D9: pozycja w języku najpóźniejszego zdarzenia, nie maksimum ze wszystkich języków");

        state = state.Merge(Entry(Pl, T0.AddMinutes(-5), position: 900));
        state.LastVersionId.Should().Be(En.VersionId, "spóźnione zdarzenie innej wersji nie zmienia wersji");
        state.MaxPosition.Should().Be(40);
        state.Positions["pl"].Should().Be(900, "pozycja języka i tak bierze maksimum");
    }

    [Fact]
    public void A_late_event_of_the_latest_version_refreshes_max_position()
    {
        var state = ProgressSnapshot.Start(Entry(Pl, T0.AddMinutes(5), position: 100))
            .Merge(Entry(Pl, T0, position: 300));

        state.MaxPosition.Should().Be(300);
        state.LastActivityAt.Should().Be(T0.AddMinutes(5));
    }

    [Fact]
    public void A_position_never_goes_back_in_its_language()
        => ProgressSnapshot.Start(Entry(Pl, T0, position: 300)).Merge(Entry(Pl, T0.AddMinutes(1), position: 10)).MaxPosition.Should().Be(300);
}
