using Materials.Catalog.Domain.ContentVersions.Events;
using Materials.Contracts;
using Materials.Shared.Application;

namespace Materials.Catalog.Application.IntegrationEvents;

/// <summary><see cref="ContentVersionWithdrawn"/> → <see cref="ContentWithdrawn"/> (D6: tylko jawne wycofanie albo usunięcie).</summary>
internal sealed class ContentVersionWithdrawnTranslator : IntegrationEventTranslator<ContentVersionWithdrawn>
{
    protected override object Translate(ContentVersionWithdrawn e)
        => new ContentWithdrawn(Guid.NewGuid(), e.OccurredAt, e.ContentId.Value, e.Slug, e.VersionId.Value, e.Language);
}
