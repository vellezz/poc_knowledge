using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Progress.RecordProgress;

[RequiresScope(MaterialsScopes.Activity)]
public sealed record RecordProgress(
    Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId, Guid VersionId,
    int? ProgressPercent, int? Position, int? TimeSpentSecDelta)
    : ICommand, IRerunnableCommand;
