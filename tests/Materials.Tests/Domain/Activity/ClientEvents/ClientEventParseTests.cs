using Materials.Activity.Domain.ClientEvents;
using static Materials.Tests.Domain.Activity.ActivitySamples;

namespace Materials.Tests.Domain.Activity.ClientEvents;

public class ClientEventParseTests
{
    private static readonly Guid Content = Guid.NewGuid();
    private static readonly Guid Version = Guid.NewGuid();

    private static string? Reason(ClientEventInput input) => ClientEvent.Parse(input, T0).IgnoredReason;

    [Fact]
    public void An_unknown_type_is_ignored_without_looking_at_the_fields()
        => Reason(Input("liked", percent: 500)).Should().Be(IgnoreReason.UnknownType);

    [Theory]
    [InlineData(ClientEventTypes.ContentOpened)]
    [InlineData(ClientEventTypes.Progress)]
    [InlineData(ClientEventTypes.ChecklistItem)]
    [InlineData(ClientEventTypes.Rating)]
    [InlineData(ClientEventTypes.FavoriteAdded)]
    [InlineData(ClientEventTypes.FavoriteRemoved)]
    [InlineData(ClientEventTypes.CourseEnrolled)]
    [InlineData(ClientEventTypes.LessonOpened)]
    public void An_event_without_the_fields_its_type_needs_is_invalid(string type)
        => Reason(Input(type)).Should().Be(IgnoreReason.InvalidValue);

    [Fact]
    public void Each_type_becomes_its_own_event_with_the_clamped_time_and_typed_values()
    {
        var at = T0.AddMinutes(5);
        var opened = Input(ClientEventTypes.ContentOpened, Content, Version);
        ClientEvent.Parse(opened, at).Event.Should().Be(new OpenContent(opened.ClientEventId, at, Content, Version));

        var progress = (ReportProgress)ClientEvent.Parse(Input(ClientEventTypes.Progress, Content, Version, percent: 40, position: 12, delta: 30), at).Event!;
        (progress.OccurredAt, progress.Percent!.Value.Value, progress.Position!.Value.Value, progress.TimeSpent!.Value.Seconds)
            .Should().Be((at, 40, 12, 30));
        progress.Type.Should().Be("progress");

        var check = (MarkChecklistItem)ClientEvent.Parse(Input(ClientEventTypes.ChecklistItem, Content, Version, blockId: "l1", itemId: "i1", done: true), at).Event!;
        (check.Item.BlockId, check.Item.ItemId, check.Done).Should().Be(("l1", "i1", true));

        ((RateContent)ClientEvent.Parse(Input(ClientEventTypes.Rating, Content, rating: 4), at).Event!).Rating.Value.Should().Be(4);
        ClientEvent.Parse(Input(ClientEventTypes.FavoriteAdded, Content), at).Event.Should().BeOfType<AddFavorite>();
        ClientEvent.Parse(Input(ClientEventTypes.FavoriteRemoved, Content), at).Event.Should().BeOfType<RemoveFavorite>();
        ClientEvent.Parse(Input(ClientEventTypes.CourseEnrolled, courseId: Content, courseVersionId: Version), at).Event.Should().BeOfType<EnrollInCourse>();
        ClientEvent.Parse(Input(ClientEventTypes.LessonOpened, courseId: Content, lessonId: Version), at).Event.Should().BeOfType<OpenLesson>();
    }

    [Theory]
    [InlineData(-1, null, null)]
    [InlineData(101, null, null)]
    [InlineData(null, -1, null)]
    [InlineData(null, null, -1)]
    [InlineData(null, null, 86_401)]
    public void Progress_values_out_of_range_are_invalid(int? percent, int? position, int? delta)
        => Reason(Input(ClientEventTypes.Progress, Content, Version, percent, position, delta)).Should().Be(IgnoreReason.InvalidValue);

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(100, int.MaxValue, 86_400)]
    public void Progress_values_on_the_limits_are_accepted(int percent, int position, int delta)
        => Reason(Input(ClientEventTypes.Progress, Content, Version, percent, position, delta)).Should().BeNull();

    [Fact]
    public void Progress_without_any_value_is_a_valid_event()
        => ClientEvent.Parse(Input(ClientEventTypes.Progress, Content, Version), T0).Event.Should().BeOfType<ReportProgress>()
            .Which.Should().Match<ReportProgress>(p => p.Percent == null && p.Position == null && p.TimeSpent == null);

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void A_rating_outside_one_to_five_is_invalid(int rating)
        => Reason(Input(ClientEventTypes.Rating, Content, rating: rating)).Should().Be(IgnoreReason.InvalidValue);

    [Theory]
    [InlineData("", "i1", true)]
    [InlineData("l1", "", true)]
    [InlineData("l1", "i1", null)]
    [InlineData(null, "i1", true)]
    public void A_checklist_event_needs_both_ids_and_done(string? blockId, string? itemId, bool? done)
        => Reason(Input(ClientEventTypes.ChecklistItem, Content, Version, blockId: blockId, itemId: itemId, done: done)).Should().Be(IgnoreReason.InvalidValue);

    [Fact]
    public void Checklist_ids_longer_than_200_characters_are_invalid()
    {
        Reason(Input(ClientEventTypes.ChecklistItem, Content, Version, blockId: new string('b', 200), itemId: new string('i', 200), done: false)).Should().BeNull();
        Reason(Input(ClientEventTypes.ChecklistItem, Content, Version, blockId: new string('b', 201), itemId: "i", done: false)).Should().Be(IgnoreReason.InvalidValue);
        Reason(Input(ClientEventTypes.ChecklistItem, Content, Version, blockId: "b", itemId: new string('i', 201), done: false)).Should().Be(IgnoreReason.InvalidValue);
    }

    [Fact]
    public void Fields_the_type_does_not_use_are_not_checked()
        => Reason(Input(ClientEventTypes.FavoriteAdded, Content, percent: 999, rating: 0, blockId: "")).Should().BeNull();
}
