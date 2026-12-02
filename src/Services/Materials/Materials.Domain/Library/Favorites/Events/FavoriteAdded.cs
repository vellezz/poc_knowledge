using Materials.Domain.Library.Common;
using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Favorites.Events;

public sealed record FavoriteAdded(UserId UserId, Guid ContentId, DateTimeOffset OccurredAt) : IDomainEvent;
