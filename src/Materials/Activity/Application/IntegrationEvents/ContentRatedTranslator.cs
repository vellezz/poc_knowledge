using Materials.Activity.Domain.Ratings.Events;
using Materials.Shared.Application;
using Contract = Materials.Contracts;

namespace Materials.Activity.Application.IntegrationEvents;

/// <summary><see cref="ContentRated"/> → <see cref="Contract.ContentRated"/>.</summary>
internal sealed class ContentRatedTranslator : IntegrationEventTranslator<ContentRated>
{
    protected override object Translate(ContentRated e)
        => new Contract.ContentRated(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId, e.Rating);
}
