using Materials.Activity.Domain.Common;
using Materials.Shared.Domain;

namespace Materials.Activity.Domain.Ratings.Events;

public sealed record ContentRated(UserId UserId, Guid ContentId, int Rating, DateTimeOffset OccurredAt) : IDomainEvent;
