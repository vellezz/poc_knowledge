using Materials.Activity.Domain.Common;
using Materials.Shared.Domain;

namespace Materials.Activity.Domain.Favorites.Events;

public sealed record FavoriteAdded(UserId UserId, Guid ContentId, DateTimeOffset OccurredAt) : IDomainEvent;
