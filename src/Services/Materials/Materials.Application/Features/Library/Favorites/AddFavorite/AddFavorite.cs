using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Favorites.AddFavorite;

[RequiresScope(MaterialsScopes.Activity)]
public sealed record AddFavorite(Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId)
    : ICommand, IRerunnableCommand;
