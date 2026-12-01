using Materials.Catalog.Domain.ContentVersions.Events;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Contracts;
using Materials.Shared.Application;

namespace Materials.Catalog.Application.IntegrationEvents;

/// <summary><see cref="ContentVersionPublished"/> → <see cref="ContentPublished"/> (experience i tagi w porządku porządkowym).</summary>
internal sealed class ContentVersionPublishedTranslator : IntegrationEventTranslator<ContentVersionPublished>
{
    protected override object Translate(ContentVersionPublished e) => new ContentPublished(
        Guid.NewGuid(), e.OccurredAt, e.ContentId.Value, e.Slug, e.VersionId.Value, e.Language, EnumText.ToText(e.Type),
        [.. e.Experiences.Order(StringComparer.Ordinal)],
        [.. e.Tags.Order(StringComparer.Ordinal)],
        e.IsMajorChange);
}
