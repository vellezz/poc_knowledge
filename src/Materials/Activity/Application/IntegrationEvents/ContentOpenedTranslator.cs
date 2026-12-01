using Materials.Activity.Domain.Progress.Events;
using Materials.Shared.Application;
using Contract = Materials.Contracts;

namespace Materials.Activity.Application.IntegrationEvents;

/// <summary><see cref="ContentOpened"/> → <see cref="Contract.ContentOpened"/>.</summary>
internal sealed class ContentOpenedTranslator : IntegrationEventTranslator<ContentOpened>
{
    protected override object Translate(ContentOpened e)
        => new Contract.ContentOpened(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId, e.VersionId, e.Language);
}
