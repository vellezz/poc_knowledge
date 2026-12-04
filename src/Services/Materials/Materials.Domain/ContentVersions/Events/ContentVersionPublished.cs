using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Domain.ContentVersions.Events;

public sealed record ContentVersionPublished(
    ContentId ContentId, Slug Slug, ContentType Type, ContentVersionId VersionId, LanguageCode Language,
    IReadOnlyList<ExperienceCode> Experiences, IReadOnlyList<DictionaryCode> Tags, bool IsMajorChange, DateTimeOffset OccurredAt) : IDomainEvent;
