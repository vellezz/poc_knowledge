using Materials.Domain.Library.Common;
using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Progress.Events;

/// <summary>Materiał przeszedł do ukończonych (raz na użytkownika i materiał).</summary>
public sealed record ContentCompleted(UserId UserId, Guid ContentId, Guid VersionId, string Language, DateTimeOffset OccurredAt) : IDomainEvent;
