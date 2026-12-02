using Materials.Domain.Library.Favorites.Events;
using Materials.Application.BuildingBlocks;
using Contract = Materials.Contracts;

namespace Materials.Application.Library.IntegrationEvents;

/// <summary><see cref="FavoriteAdded"/> → <see cref="Contract.FavoriteAdded"/>.</summary>
internal sealed class FavoriteAddedTranslator(IIntegrationEventPublisher publisher) : IDomainEventHandler<FavoriteAdded>
{
    public Task HandleAsync(FavoriteAdded e, CancellationToken ct)
        => publisher.PublishAsync(new Contract.FavoriteAdded(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId), ct);
}
