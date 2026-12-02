using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Domain.ContentVersions.Events;

/// <summary>Wersja materiału została opublikowana; fakty z migawki, z której policzono blokady publikacji.</summary>
public sealed record ContentVersionPublished(
    ContentId ContentId, Slug Slug, ContentType Type, ContentVersionId VersionId, LanguageCode Language,
    IReadOnlyList<ExperienceCode> Experiences, IReadOnlyList<string> Tags, bool IsMajorChange, DateTimeOffset OccurredAt) : IDomainEvent;
