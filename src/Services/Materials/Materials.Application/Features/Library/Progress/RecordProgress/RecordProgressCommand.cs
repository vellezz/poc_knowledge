using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Progress.RecordProgress;

public sealed record RecordProgressCommand(
    Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId, Guid VersionId,
    int? ProgressPercent, int? Position, int? TimeSpentSecDelta)
    : ICommand;
