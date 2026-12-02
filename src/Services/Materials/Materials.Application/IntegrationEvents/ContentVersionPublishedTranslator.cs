using Materials.Application.BuildingBlocks;
using Materials.Contracts;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions.Events;

namespace Materials.Application.IntegrationEvents;

/// <summary><see cref="ContentVersionPublished"/> → <see cref="ContentPublished"/> (experience i tagi w porządku porządkowym).</summary>
internal sealed class ContentVersionPublishedTranslator(IIntegrationEventPublisher publisher) : IDomainEventHandler<ContentVersionPublished>
{
    public Task HandleAsync(ContentVersionPublished e, CancellationToken ct) => publisher.PublishAsync(new ContentPublished(
        Guid.NewGuid(), e.OccurredAt, e.ContentId.Value, e.Slug.Value, e.VersionId.Value, e.Language.Value, EnumText.ToText(e.Type),
        [.. e.Experiences.Select(x => x.Value).Order(StringComparer.Ordinal)],
        [.. e.Tags.Order(StringComparer.Ordinal)],
        e.IsMajorChange), ct);
}
