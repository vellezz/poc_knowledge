using Materials.Domain.Library.Progress.Events;
using Materials.Application.BuildingBlocks;
using Contract = Materials.Contracts;

namespace Materials.Application.Library.IntegrationEvents;

/// <summary><see cref="ContentCompleted"/> → <see cref="Contract.ContentCompleted"/>.</summary>
internal sealed class ContentCompletedTranslator : IntegrationEventTranslator<ContentCompleted>
{
    protected override object Translate(ContentCompleted e)
        => new Contract.ContentCompleted(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId, e.VersionId, e.Language);
}
