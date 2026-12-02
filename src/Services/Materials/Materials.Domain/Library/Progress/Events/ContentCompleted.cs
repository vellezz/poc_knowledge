using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Progress.Events;

public sealed record ContentCompleted(UserId UserId, Guid ContentId, Guid VersionId, LanguageCode Language, DateTimeOffset OccurredAt) : IDomainEvent;
