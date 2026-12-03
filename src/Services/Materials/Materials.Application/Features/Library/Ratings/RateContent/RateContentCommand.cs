using Materials.Application.Features.Library.ClientEvents;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Ratings.RateContent;

public sealed record RateContentCommand(Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId, int Rating)
    : IClientEventCommand;
