using Materials.Domain.ContentVersions.Events;
using Materials.Domain.Common;
using Materials.Contracts;
using Materials.Application.BuildingBlocks;

namespace Materials.Application.IntegrationEvents;

/// <summary><see cref="ContentVersionPublished"/> → <see cref="ContentPublished"/> (experience i tagi w porządku porządkowym).</summary>
internal sealed class ContentVersionPublishedTranslator : IntegrationEventTranslator<ContentVersionPublished>
{
    protected override object Translate(ContentVersionPublished e) => new ContentPublished(
        Guid.NewGuid(), e.OccurredAt, e.ContentId.Value, e.Slug, e.VersionId.Value, e.Language, EnumText.ToText(e.Type),
        [.. e.Experiences.Order(StringComparer.Ordinal)],
        [.. e.Tags.Order(StringComparer.Ordinal)],
        e.IsMajorChange);
}
