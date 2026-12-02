using Materials.Application.IntegrationEvents;
using Materials.Contracts;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.CourseVersions.Events;

namespace Materials.Application.Tests.IntegrationEvents;

/// <summary>Tłumacze zdarzeń katalogu na kontrakty: pola, posortowane kody i czas ze zdarzenia domenowego.</summary>
public class TranslatorTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_content_publication_carries_the_snapshot_with_sorted_codes()
    {
        var e = new ContentVersionPublished(ContentId.New(), "sen", ContentType.Audio, ContentVersionId.New(), "pl", ["mental", "fizjo"], ["noc", "jawa"], true, At);

        new ContentVersionPublishedTranslator().Translate(e).Should().BeOfType<ContentPublished>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, ContentId = e.ContentId.Value, Slug = "sen", VersionId = e.VersionId.Value, Language = "pl", ContentType = "audio",
            Experiences = new[] { "fizjo", "mental" }, Tags = new[] { "jawa", "noc" }, IsMajorChange = true,
        });
    }

    [Fact]
    public void A_content_withdrawal_names_the_content_version_and_language()
    {
        var e = new ContentVersionWithdrawn(ContentId.New(), "sen", ContentVersionId.New(), "pl", At);

        new ContentVersionWithdrawnTranslator().Translate(e).Should().BeOfType<ContentWithdrawn>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, ContentId = e.ContentId.Value, Slug = "sen", VersionId = e.VersionId.Value, Language = "pl",
        });
    }

    [Fact]
    public void A_course_publication_carries_the_snapshot_with_sorted_codes()
    {
        var e = new CourseVersionPublished(CourseId.New(), "kurs", CourseVersionId.New(), "pl", ["mental", "fizjo"], ["b", "a"], false, At);

        new CourseVersionPublishedTranslator().Translate(e).Should().BeOfType<CoursePublished>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, CourseId = e.CourseId.Value, Slug = "kurs", CourseVersionId = e.VersionId.Value, Language = "pl",
            Experiences = new[] { "fizjo", "mental" }, Tags = new[] { "a", "b" }, IsMajorChange = false,
        });
    }

    [Fact]
    public void A_course_withdrawal_names_the_course_version_and_language()
    {
        var e = new CourseVersionWithdrawn(CourseId.New(), "kurs", CourseVersionId.New(), "pl", At);

        new CourseVersionWithdrawnTranslator().Translate(e).Should().BeOfType<CourseWithdrawn>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, CourseId = e.CourseId.Value, Slug = "kurs", CourseVersionId = e.VersionId.Value, Language = "pl",
        });
    }
}
