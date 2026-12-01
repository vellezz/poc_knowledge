using Materials.Activity.Domain.Favorites.Events;
using Materials.Shared.Application;
using Contract = Materials.Contracts;

namespace Materials.Activity.Application.IntegrationEvents;

/// <summary><see cref="FavoriteAdded"/> → <see cref="Contract.FavoriteAdded"/>.</summary>
internal sealed class FavoriteAddedTranslator : IntegrationEventTranslator<FavoriteAdded>
{
    protected override object Translate(FavoriteAdded e)
        => new Contract.FavoriteAdded(Guid.CreateVersion7(), e.OccurredAt, e.UserId.Value, e.ContentId);
}
