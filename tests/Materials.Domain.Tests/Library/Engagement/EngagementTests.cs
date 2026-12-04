using Materials.Domain.Library.CatalogView;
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
        var favorite = Favorite.Add(User, FavoriteKind.Content, ContentId, T0);

        (favorite.UserId, favorite.Kind, favorite.SubjectId, favorite.AddedAt).Should().Be((User, FavoriteKind.Content, ContentId, T0));
        favorite.DomainEvents.Should().Equal(new FavoriteAdded(User, FavoriteKind.Content, ContentId, T0));

        var courseId = Guid.NewGuid();
        var course = Favorite.Add(User, FavoriteKind.Course, courseId, T0);
        (course.Kind, course.SubjectId).Should().Be((FavoriteKind.Course, courseId));
        course.DomainEvents.Should().Equal(new FavoriteAdded(User, FavoriteKind.Course, courseId, T0));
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
        ChecklistItemRef[] checklist = [new("l1", "i1")];
        var state = ChecklistState.Mark(User, ContentId, checklist, checklist[0], done: true, T0).Ok();

        state.MarkAgain(checklist, false, T0.AddMinutes(offsetMinutes)).IsSuccess.Should().BeTrue();

        (state.BlockId, state.ItemId).Should().Be(("l1", "i1"));
        (state.Done, state.At).Should().Be(changes ? (false, T0.AddMinutes(offsetMinutes)) : (true, T0));
    }

    [Fact]
    public void A_checklist_item_must_belong_to_the_checklists_of_the_version()
    {
        ChecklistItemRef[] checklist = [new("l1", "i1")];

        ChecklistState.Mark(User, ContentId, checklist, new ChecklistItemRef("l1", "i2"), done: true, T0).Failure.Should().Be(ChecklistStateErrors.UnknownItem);
        ChecklistState.Mark(User, ContentId, checklist, new ChecklistItemRef("x1", "i1"), done: true, T0).Failure.Should().Be(ChecklistStateErrors.UnknownItem);

        var state = ChecklistState.Mark(User, ContentId, checklist, checklist[0], done: true, T0).Ok();
        state.MarkAgain([new ChecklistItemRef("l1", "i9")], false, T0.AddMinutes(1)).Failure.Should().Be(ChecklistStateErrors.UnknownItem);
        (state.Done, state.At).Should().Be((true, T0), "wersja bez tej pozycji niczego nie zmienia");
    }

    [Theory]
    [InlineData("", "i1", "blockId")]
    [InlineData(" ", "i1", "blockId")]
    [InlineData("l1", "", "itemId")]
    public void Checklist_ids_must_not_be_empty(string blockId, string itemId, string field)
        => ChecklistState.Mark(User, ContentId, [new ChecklistItemRef(blockId, itemId)], new ChecklistItemRef(blockId, itemId), done: true, T0)
            .Failure!.Errors.Select(e => (e.Field, e.Code)).Should().Equal((field, "invalid_value"));

    [Theory]
    [InlineData(200, true)]
    [InlineData(201, false)]
    public void Checklist_ids_have_at_most_200_characters(int length, bool valid)
    {
        var block = new ChecklistItemRef(new string('b', length), "i");
        var item = new ChecklistItemRef("b", new string('i', length));

        ChecklistState.Mark(User, ContentId, [block], block, done: true, T0).IsSuccess.Should().Be(valid);
        ChecklistState.Mark(User, ContentId, [item], item, done: true, T0).IsSuccess.Should().Be(valid);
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
