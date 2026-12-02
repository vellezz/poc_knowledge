using Materials.Domain.Library.Ratings.Events;
using Materials.Application.BuildingBlocks;
using Contract = Materials.Contracts;

namespace Materials.Application.Library.IntegrationEvents;

/// <summary><see cref="ContentRated"/> → <see cref="Contract.ContentRated"/>.</summary>
internal sealed class ContentRatedTranslator : IntegrationEventTranslator<ContentRated>
{
    protected override object Translate(ContentRated e)
        => new Contract.ContentRated(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId, e.Rating);
}
