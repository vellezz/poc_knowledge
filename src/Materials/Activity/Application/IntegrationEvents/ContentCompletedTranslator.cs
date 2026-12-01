using Materials.Activity.Domain.Progress.Events;
using Materials.Shared.Application;
using Contract = Materials.Contracts;

namespace Materials.Activity.Application.IntegrationEvents;

/// <summary><see cref="ContentCompleted"/> → <see cref="Contract.ContentCompleted"/>.</summary>
internal sealed class ContentCompletedTranslator : IntegrationEventTranslator<ContentCompleted>
{
    protected override object Translate(ContentCompleted e)
        => new Contract.ContentCompleted(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId, e.VersionId, e.Language);
}
