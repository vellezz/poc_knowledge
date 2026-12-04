using Materials.Application.IntegrationEvents;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.CourseVersions.Events;
using Materials.Domain.Library.Common;
using Contract = Materials.Contracts;
using Enrollments = Materials.Domain.Library.Enrollments.Events;
using Materials.Domain.Library.Favorites;
using Favorites = Materials.Domain.Library.Favorites.Events;
using Progress = Materials.Domain.Library.Progress.Events;
using Ratings = Materials.Domain.Library.Ratings.Events;

namespace Materials.Application.Tests.IntegrationEvents;

public class IntegrationEventMapperTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);
    private static readonly UserId User = UserId.Create("user-1").Ok();

    [Fact]
    public void A_content_publication_carries_the_snapshot_with_sorted_codes()
    {
        var e = new ContentVersionPublished(ContentId.New(), Slug.Create("sen").Ok(), ContentType.Audio, ContentVersionId.New(), Lang("pl"), [Exp("mental"), Exp("fizjo")], [Dict("noc"), Dict("jawa")], true, At);

        IntegrationEventMapper.From(e).Should().BeOfType<Contract.ContentPublished>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, ContentId = e.ContentId.Value, Slug = "sen", VersionId = e.VersionId.Value, Language = "pl", ContentType = "audio",
            Experiences = new[] { "fizjo", "mental" }, Tags = new[] { "jawa", "noc" }, IsMajorChange = true,
        });
    }

    [Fact]
    public void A_content_withdrawal_names_the_content_version_and_language()
    {
        var e = new ContentVersionWithdrawn(ContentId.New(), Slug.Create("sen").Ok(), ContentVersionId.New(), Lang("pl"), At);

        IntegrationEventMapper.From(e).Should().BeOfType<Contract.ContentWithdrawn>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, ContentId = e.ContentId.Value, Slug = "sen", VersionId = e.VersionId.Value, Language = "pl",
        });
    }

    [Fact]
    public void A_course_publication_carries_the_snapshot_with_sorted_codes()
    {
        var e = new CourseVersionPublished(CourseId.New(), Slug.Create("kurs").Ok(), CourseVersionId.New(), Lang("pl"), [Exp("mental"), Exp("fizjo")], [Dict("b"), Dict("a")], false, At);

        IntegrationEventMapper.From(e).Should().BeOfType<Contract.CoursePublished>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, CourseId = e.CourseId.Value, Slug = "kurs", CourseVersionId = e.VersionId.Value, Language = "pl",
            Experiences = new[] { "fizjo", "mental" }, Tags = new[] { "a", "b" }, IsMajorChange = false,
        });
    }

    [Fact]
    public void A_course_withdrawal_names_the_course_version_and_language()
    {
        var e = new CourseVersionWithdrawn(CourseId.New(), Slug.Create("kurs").Ok(), CourseVersionId.New(), Lang("pl"), At);

        IntegrationEventMapper.From(e).Should().BeOfType<Contract.CourseWithdrawn>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, CourseId = e.CourseId.Value, Slug = "kurs", CourseVersionId = e.VersionId.Value, Language = "pl",
        });
    }

    [Fact]
    public void Opening_and_completing_a_content_carry_the_version_and_its_language()
    {
        var (contentId, versionId) = (Guid.NewGuid(), Guid.NewGuid());

        IntegrationEventMapper.From(new Progress.ContentOpened(User, contentId, versionId, Lang("en"), At))
            .Should().BeOfType<Contract.ContentOpened>().Which.Should().BeEquivalentTo(new
            {
                OccurredAt = At, UserId = "user-1", ContentId = contentId, VersionId = versionId, Language = "en",
            });
        IntegrationEventMapper.From(new Progress.ContentCompleted(User, contentId, versionId, Lang("en"), At))
            .Should().BeOfType<Contract.ContentCompleted>().Which.Should().BeEquivalentTo(new
            {
                OccurredAt = At, UserId = "user-1", ContentId = contentId, VersionId = versionId, Language = "en",
            });
    }

    [Fact]
    public void A_rating_and_a_favorite_carry_the_content()
    {
        var contentId = Guid.NewGuid();

        IntegrationEventMapper.From(new Ratings.ContentRated(User, contentId, 4, At))
            .Should().BeOfType<Contract.ContentRated>().Which.Should().BeEquivalentTo(new
            {
                OccurredAt = At, UserId = "user-1", ContentId = contentId, Rating = 4,
            });
        IntegrationEventMapper.From(new Favorites.FavoriteAdded(User, FavoriteKind.Content, contentId, At))
            .Should().BeOfType<Contract.FavoriteAdded>().Which.Should().BeEquivalentTo(new
            {
                OccurredAt = At, UserId = "user-1", ContentId = contentId,
            });
        var courseId = Guid.NewGuid();
        IntegrationEventMapper.From(new Favorites.FavoriteAdded(User, FavoriteKind.Course, courseId, At))
            .Should().BeOfType<Contract.CourseFavoriteAdded>().Which.Should().BeEquivalentTo(new
            {
                OccurredAt = At, UserId = "user-1", CourseId = courseId,
            });
    }

    [Fact]
    public void Enrolling_in_and_completing_a_course_carry_the_course_version_and_its_language()
    {
        var (courseId, versionId) = (Guid.NewGuid(), Guid.NewGuid());

        IntegrationEventMapper.From(new Enrollments.CourseEnrolled(User, courseId, versionId, Lang("pl"), At))
            .Should().BeOfType<Contract.CourseEnrolled>().Which.Should().BeEquivalentTo(new
            {
                OccurredAt = At, UserId = "user-1", CourseId = courseId, CourseVersionId = versionId, Language = "pl",
            });
        IntegrationEventMapper.From(new Enrollments.CourseCompleted(User, courseId, versionId, Lang("pl"), At))
            .Should().BeOfType<Contract.CourseCompleted>().Which.Should().BeEquivalentTo(new
            {
                OccurredAt = At, UserId = "user-1", CourseId = courseId, CourseVersionId = versionId, Language = "pl",
            });
    }
}
