using Materials.Activity.Domain.Checklists;
using Materials.Activity.Domain.ClientEvents;
using Materials.Activity.Domain.Favorites;
using Materials.Activity.Domain.Favorites.Events;
using Materials.Activity.Domain.Quizzes;
using Materials.Activity.Domain.Ratings;
using Materials.Activity.Domain.Ratings.Events;
using static Materials.Tests.Domain.Activity.ActivitySamples;

namespace Materials.Tests.Domain.Activity.Engagement;

/// <summary>Ulubione, oceny, listy do odhaczania, zaliczenia quizów i znacznik zastosowanego zdarzenia.</summary>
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
    public void A_rating_raises_ContentRated_only_when_the_store_accepted_it()
    {
        Rating.TryCreate(4, out var four).Should().BeTrue();
        var rating = ContentRating.Submit(User, ContentId, four, T0);
        rating.DomainEvents.Should().BeEmpty();

        rating.RecordRated();
        rating.DomainEvents.Should().Equal(new ContentRated(User, ContentId, 4, T0));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(0, false)]
    [InlineData(6, false)]
    public void A_rating_is_one_to_five(int value, bool valid) => Rating.TryCreate(value, out _).Should().Be(valid);

    [Fact]
    public void A_checklist_state_keeps_the_item_ids()
    {
        ChecklistItem.TryCreate("l1", "i1", out var item).Should().BeTrue();
        var state = ChecklistState.Mark(User, ContentId, item!, done: true, T0);

        (state.BlockId, state.ItemId, state.Done, state.At).Should().Be(("l1", "i1", true, T0));
    }

    [Fact]
    public void A_quiz_keeps_its_earliest_completion_time()
    {
        QuizCompletion.Earliest(T0, T0.AddMinutes(5)).Should().Be(T0);
        QuizCompletion.Earliest(T0, T0.AddMinutes(-5)).Should().Be(T0.AddMinutes(-5));
        var quiz = Guid.NewGuid();
        var completion = QuizCompletion.Record(User, quiz, T0);
        (completion.UserId, completion.QuizId, completion.CompletedAt).Should().Be((User, quiz, T0));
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
