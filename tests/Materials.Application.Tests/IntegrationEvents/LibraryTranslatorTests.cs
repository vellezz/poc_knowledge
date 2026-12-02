using Materials.Application.IntegrationEvents;
using Materials.Application.Tests.Fakes;
using Materials.Domain.Library.Common;
using Contract = Materials.Contracts;
using Enrollments = Materials.Domain.Library.Enrollments.Events;
using Favorites = Materials.Domain.Library.Favorites.Events;
using Progress = Materials.Domain.Library.Progress.Events;
using Ratings = Materials.Domain.Library.Ratings.Events;

namespace Materials.Application.Tests.IntegrationEvents;

/// <summary>Tłumacze zdarzeń biblioteki publikują jeden kontrakt z polami i czasem zdarzenia domenowego oraz nowym identyfikatorem zdarzenia.</summary>
public class LibraryTranslatorTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);
    private static readonly UserId User = UserId.From("user-1");
    private readonly FakeIntegrationEventPublisher _publisher = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Opening_and_completing_a_content_carry_the_version_and_its_language()
    {
        var (contentId, versionId) = (Guid.NewGuid(), Guid.NewGuid());

        await new ContentOpenedTranslator(_publisher).HandleAsync(new Progress.ContentOpened(User, contentId, versionId, Lang("en"), At), Ct);
        await new ContentCompletedTranslator(_publisher).HandleAsync(new Progress.ContentCompleted(User, contentId, versionId, Lang("en"), At), Ct);

        _publisher.Published[0].Should().BeOfType<Contract.ContentOpened>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, UserId = "user-1", ContentId = contentId, VersionId = versionId, Language = "en",
        });
        _publisher.Published[1].Should().BeOfType<Contract.ContentCompleted>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, UserId = "user-1", ContentId = contentId, VersionId = versionId, Language = "en",
        });
    }

    [Fact]
    public async Task A_rating_and_a_favorite_carry_the_content()
    {
        var contentId = Guid.NewGuid();

        await new ContentRatedTranslator(_publisher).HandleAsync(new Ratings.ContentRated(User, contentId, 4, At), Ct);
        await new FavoriteAddedTranslator(_publisher).HandleAsync(new Favorites.FavoriteAdded(User, contentId, At), Ct);

        _publisher.Published[0].Should().BeOfType<Contract.ContentRated>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, UserId = "user-1", ContentId = contentId, Rating = 4,
        });
        _publisher.Published[1].Should().BeOfType<Contract.FavoriteAdded>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, UserId = "user-1", ContentId = contentId,
        });
    }

    [Fact]
    public async Task Enrolling_in_and_completing_a_course_carry_the_course_version_and_its_language()
    {
        var (courseId, versionId) = (Guid.NewGuid(), Guid.NewGuid());

        await new CourseEnrolledTranslator(_publisher).HandleAsync(new Enrollments.CourseEnrolled(User, courseId, versionId, Lang("pl"), At), Ct);
        await new CourseCompletedTranslator(_publisher).HandleAsync(new Enrollments.CourseCompleted(User, courseId, versionId, Lang("pl"), At), Ct);

        _publisher.Published[0].Should().BeOfType<Contract.CourseEnrolled>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, UserId = "user-1", CourseId = courseId, CourseVersionId = versionId, Language = "pl",
        });
        _publisher.Published[1].Should().BeOfType<Contract.CourseCompleted>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, UserId = "user-1", CourseId = courseId, CourseVersionId = versionId, Language = "pl",
        });
    }
}
