using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Ratings.Events;

public sealed record ContentRated(UserId UserId, Guid ContentId, int Rating, DateTimeOffset OccurredAt) : IDomainEvent;
