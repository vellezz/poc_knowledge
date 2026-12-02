using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.ContentVersions.Events;

/// <summary>Wersja materiału została opublikowana; fakty z migawki, z której policzono blokady publikacji.</summary>
public sealed record ContentVersionPublished(
    ContentId ContentId, string Slug, ContentType Type, ContentVersionId VersionId, string Language,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags, bool IsMajorChange, DateTimeOffset OccurredAt) : IDomainEvent;
