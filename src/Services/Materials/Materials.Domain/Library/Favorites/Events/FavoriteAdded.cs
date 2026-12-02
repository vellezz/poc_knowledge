using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Favorites.Events;

public sealed record FavoriteAdded(UserId UserId, Guid ContentId, DateTimeOffset OccurredAt) : IDomainEvent;
