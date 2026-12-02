using Materials.Application.IntegrationEvents;
using Materials.Application.Tests.Fakes;
using Materials.Contracts;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.CourseVersions.Events;

namespace Materials.Application.Tests.IntegrationEvents;

/// <summary>
/// Tłumacze zdarzeń katalogu (handlery zdarzeń domenowych) publikują jeden kontrakt: pola, posortowane kody i czas ze zdarzenia
/// domenowego.
/// </summary>
public class TranslatorTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);
    private readonly FakeIntegrationEventPublisher _publisher = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_content_publication_carries_the_snapshot_with_sorted_codes()
    {
        var e = new ContentVersionPublished(ContentId.New(), Slug.Create("sen").Value, ContentType.Audio, ContentVersionId.New(), Lang("pl"), [Exp("mental"), Exp("fizjo")], ["noc", "jawa"], true, At);

        await new ContentVersionPublishedTranslator(_publisher).HandleAsync(e, Ct);

        _publisher.Published.Should().ContainSingle().Which.Should().BeOfType<ContentPublished>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, ContentId = e.ContentId.Value, Slug = "sen", VersionId = e.VersionId.Value, Language = "pl", ContentType = "audio",
            Experiences = new[] { "fizjo", "mental" }, Tags = new[] { "jawa", "noc" }, IsMajorChange = true,
        });
    }

    [Fact]
    public async Task A_content_withdrawal_names_the_content_version_and_language()
    {
        var e = new ContentVersionWithdrawn(ContentId.New(), Slug.Create("sen").Value, ContentVersionId.New(), Lang("pl"), At);

        await new ContentVersionWithdrawnTranslator(_publisher).HandleAsync(e, Ct);

        _publisher.Published.Should().ContainSingle().Which.Should().BeOfType<ContentWithdrawn>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, ContentId = e.ContentId.Value, Slug = "sen", VersionId = e.VersionId.Value, Language = "pl",
        });
    }

    [Fact]
    public async Task A_course_publication_carries_the_snapshot_with_sorted_codes()
    {
        var e = new CourseVersionPublished(CourseId.New(), Slug.Create("kurs").Value, CourseVersionId.New(), Lang("pl"), [Exp("mental"), Exp("fizjo")], ["b", "a"], false, At);

        await new CourseVersionPublishedTranslator(_publisher).HandleAsync(e, Ct);

        _publisher.Published.Should().ContainSingle().Which.Should().BeOfType<CoursePublished>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, CourseId = e.CourseId.Value, Slug = "kurs", CourseVersionId = e.VersionId.Value, Language = "pl",
            Experiences = new[] { "fizjo", "mental" }, Tags = new[] { "a", "b" }, IsMajorChange = false,
        });
    }

    [Fact]
    public async Task A_course_withdrawal_names_the_course_version_and_language()
    {
        var e = new CourseVersionWithdrawn(CourseId.New(), Slug.Create("kurs").Value, CourseVersionId.New(), Lang("pl"), At);

        await new CourseVersionWithdrawnTranslator(_publisher).HandleAsync(e, Ct);

        _publisher.Published.Should().ContainSingle().Which.Should().BeOfType<CourseWithdrawn>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = At, CourseId = e.CourseId.Value, Slug = "kurs", CourseVersionId = e.VersionId.Value, Language = "pl",
        });
    }
}
