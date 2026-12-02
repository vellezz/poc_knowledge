using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;

namespace Materials.Domain.Workflow.Events;

public sealed record VersionStateChanged(
    SubjectKind Subject, Guid VersionId, VersionState? From, VersionState To, string UserId, string? Comment, DateTimeOffset OccurredAt) : IDomainEvent;
