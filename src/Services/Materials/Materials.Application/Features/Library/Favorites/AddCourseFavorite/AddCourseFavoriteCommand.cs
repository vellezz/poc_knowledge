using Materials.Application.Features.Library.ClientEvents;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Favorites.AddCourseFavorite;

public sealed record AddCourseFavoriteCommand(Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid CourseId)
    : IClientEventCommand;
