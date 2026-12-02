using Materials.Domain.Library.Favorites.Events;
using Materials.Application.BuildingBlocks;
using Contract = Materials.Contracts;

namespace Materials.Application.Library.IntegrationEvents;

/// <summary><see cref="FavoriteAdded"/> → <see cref="Contract.FavoriteAdded"/>.</summary>
internal sealed class FavoriteAddedTranslator : IntegrationEventTranslator<FavoriteAdded>
{
    protected override object Translate(FavoriteAdded e)
        => new Contract.FavoriteAdded(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId);
}
