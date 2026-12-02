using Materials.Application.IntegrationEvents;
using Materials.Contracts;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.ContentVersions.Events;

namespace Materials.Application.Tests.IntegrationEvents;

public class ContentVersionPublishedTranslatorTests
{
    [Fact]
    public void The_contract_carries_the_publication_snapshot_with_sorted_codes_and_the_domain_time()
    {
        var at = new DateTimeOffset(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);
        var domainEvent = new ContentVersionPublished(ContentId.New(), "sen", ContentType.Audio, ContentVersionId.New(), "pl", ["mental", "fizjo"], ["noc", "jawa"], true, at);

        var contract = new ContentVersionPublishedTranslator().Translate(domainEvent);

        contract.Should().BeOfType<ContentPublished>().Which.Should().BeEquivalentTo(new
        {
            OccurredAt = at, ContentId = domainEvent.ContentId.Value, Slug = "sen", VersionId = domainEvent.VersionId.Value, Language = "pl", ContentType = "audio",
            Experiences = new[] { "fizjo", "mental" }, Tags = new[] { "jawa", "noc" }, IsMajorChange = true,
        });
    }
}
