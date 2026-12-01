using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.ContentVersions.Events;

/// <summary>Wersja materiału została opublikowana; fakty z migawki, z której policzono blokady publikacji.</summary>
public sealed record ContentVersionPublished(
    ContentId ContentId, string Slug, ContentType Type, ContentVersionId VersionId, string Language,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags, bool IsMajorChange, DateTimeOffset OccurredAt) : IDomainEvent;
