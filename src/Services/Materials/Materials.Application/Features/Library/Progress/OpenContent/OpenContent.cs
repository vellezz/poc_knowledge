using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Progress.OpenContent;

public sealed record OpenContent(Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId, Guid VersionId)
    : ICommand;
