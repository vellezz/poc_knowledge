using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Ratings.RateContent;

[RequiresScope(MaterialsScopes.Activity)]
public sealed record RateContent(Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId, int Rating)
    : ICommand, IRerunnableCommand;
