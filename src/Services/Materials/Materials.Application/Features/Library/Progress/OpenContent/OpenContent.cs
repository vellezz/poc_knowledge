using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Progress.OpenContent;

[RequiresScope(MaterialsScopes.Activity)]
public sealed record OpenContent(Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId, Guid VersionId)
    : ICommand, IRerunnableCommand;
