using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Domain.ContentVersions.Events;

public sealed record ContentVersionWithdrawn(
    ContentId ContentId, Slug Slug, ContentVersionId VersionId, LanguageCode Language, DateTimeOffset OccurredAt) : IDomainEvent;
