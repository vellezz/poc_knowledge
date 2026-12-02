using Materials.Domain.Library.Common;
using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Ratings.Events;

public sealed record ContentRated(UserId UserId, Guid ContentId, int Rating, DateTimeOffset OccurredAt) : IDomainEvent;
