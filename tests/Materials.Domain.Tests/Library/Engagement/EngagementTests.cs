using Materials.Domain.Library.Checklists;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Favorites;
using Materials.Domain.Library.Favorites.Events;
using Materials.Domain.Library.Quizzes;
using Materials.Domain.Library.Ratings;
using Materials.Domain.Library.Ratings.Events;
using static Materials.Domain.Tests.Library.ActivitySamples;

namespace Materials.Domain.Tests.Library.Engagement;

public class EngagementTests
{
    [Fact]
    public void Adding_a_favorite_raises_FavoriteAdded()
    {
        var favorite = Favorite.Add(User, ContentId, T0);

        (favorite.UserId, favorite.ContentId, favorite.AddedAt).Should().Be((User, ContentId, T0));
        favorite.DomainEvents.Should().Equal(new FavoriteAdded(User, ContentId, T0));
    }

    [Fact]
    public void A_first_rating_raises_ContentRated()
    {
        var rating = ContentRating.Submit(User, ContentId, 4, T0).Ok();

        (rating.Rating, rating.At).Should().Be((4, T0));
        rating.DomainEvents.Should().Equal(new ContentRated(User, ContentId, 4, T0));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void A_rating_is_one_to_five(int value, bool valid)
    {
        ContentRating.Submit(User, ContentId, value, T0).IsSuccess.Should().Be(valid);

        var rating = ContentRating.Submit(User, ContentId, 3, T0).Ok();
        rating.Replace(value, T0.AddMinutes(1)).IsSuccess.Should().Be(valid);
        rating.Rating.Should().Be(valid ? value : 3);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void A_later_rating_replaces_the_stored_one_and_an_older_one_changes_nothing(int offsetMinutes, bool replaces)
    {
        var rating = ContentRating.Submit(User, ContentId, 2, T0).Ok();
        rating.ClearDomainEvents();

        rating.Replace(5, T0.AddMinutes(offsetMinutes)).IsSuccess.Should().BeTrue();

        (rating.Rating, rating.At).Should().Be(replaces ? (5, T0.AddMinutes(offsetMinutes)) : (2, T0));
        rating.DomainEvents.Should().HaveCount(replaces ? 1 : 0);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void A_checklist_item_follows_the_latest_event(int offsetMinutes, bool changes)
    {
        var state = ChecklistState.Mark(User, ContentId, "l1", "i1", done: true, T0);

        state.MarkAgain(false, T0.AddMinutes(offsetMinutes)).IsSuccess.Should().BeTrue();

        (state.BlockId, state.ItemId).Should().Be(("l1", "i1"));
        (state.Done, state.At).Should().Be(changes ? (false, T0.AddMinutes(offsetMinutes)) : (true, T0));
    }

    [Fact]
    public void Later_deliveries_of_a_quiz_completion_keep_the_earliest_time_without_events()
    {
        var quiz = Guid.NewGuid();
        var completion = QuizCompletion.Record(User, quiz, T0);

        completion.RecordAgain(T0.AddMinutes(5));
        completion.CompletedAt.Should().Be(T0);
        completion.RecordAgain(T0.AddMinutes(-5));
        completion.CompletedAt.Should().Be(T0.AddMinutes(-5));
        completion.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void An_applied_event_is_marked_for_its_user_and_client_event_id()
    {
        var clientEventId = Guid.NewGuid();
        var marker = ProcessedClientEvent.For(User, clientEventId, T0);

        (marker.UserId, marker.ClientEventId, marker.ReceivedAt).Should().Be((User, clientEventId, T0));
        ProcessedClientEvent.For(User, clientEventId, T0).Id.Should().NotBe(marker.Id);
    }
}
