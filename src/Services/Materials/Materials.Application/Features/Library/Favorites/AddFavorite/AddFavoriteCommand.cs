using Materials.Application.Features.Library.ClientEvents;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Favorites.AddFavorite;

public sealed record AddFavoriteCommand(Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId)
    : IClientEventCommand;
