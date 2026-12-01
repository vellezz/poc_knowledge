using Materials.Activity.Domain.ClientEvents;
using Materials.Activity.Domain.Progress;
using Materials.Activity.Domain.Progress.Events;
using static Materials.Tests.Domain.Activity.ActivitySamples;

namespace Materials.Tests.Domain.Activity.Progress;

public class ContentProgressTests
{
    [Fact]
    public void Opening_raises_ContentOpened_every_time_with_the_version_language()
    {
        var version = Version("en");
        var progress = ContentProgress.Of(User, ContentId);

        var entry = progress.Open(version, T0);
        progress.Open(version, T0.AddMinutes(1));

        entry.Should().Be(new ProgressEntry(version, T0, null, null, null));
        progress.DomainEvents.Should().Equal(
            new ContentOpened(User, ContentId, version.VersionId, "en", T0),
            new ContentOpened(User, ContentId, version.VersionId, "en", T0.AddMinutes(1)));
    }

    [Fact]
    public void Reported_progress_is_an_entry_without_an_opening_event()
    {
        var version = Version();
        var progress = ContentProgress.Of(User, ContentId);
        var input = Input(ClientEventTypes.Progress, ContentId, version.VersionId, percent: 50, position: 10, delta: 20);
        var report = (ReportProgress)ClientEvent.Parse(input, T0).Event!;

        var entry = progress.Report(report, version);

        (entry.PercentOrZero, entry.Position!.Value.Value, entry.SecondsOrZero, entry.At).Should().Be((50, 10, 20L, T0));
        progress.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void A_completion_claimed_by_the_store_is_recorded_exactly_once()
    {
        var version = Version();
        var progress = ContentProgress.Of(User, ContentId);

        progress.RecordCompletion(version, T0);

        progress.DomainEvents.Should().Equal(new ContentCompleted(User, ContentId, version.VersionId, "pl", T0));
        var again = () => progress.RecordCompletion(version, T0.AddMinutes(1));
        again.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void A_version_of_another_content_is_a_programming_error()
    {
        var progress = ContentProgress.Of(User, Guid.NewGuid());
        var open = () => progress.Open(Version(), T0);
        open.Should().Throw<InvalidOperationException>();
    }
}
