using Materials.Application.Features.Library.ClientEvents;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Progress.OpenContent;

public sealed record OpenContentCommand(Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId, Guid VersionId)
    : IClientEventCommand;
