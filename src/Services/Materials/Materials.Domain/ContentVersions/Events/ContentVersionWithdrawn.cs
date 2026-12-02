using Materials.Domain.Contents;
using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.ContentVersions.Events;

/// <summary>
/// Opublikowana wersja materiału przestała być dostępna: jawne wycofanie albo usunięcie materiału (D6). Zastąpienie
/// przez publikację nowszej wersji tego zdarzenia nie podnosi.
/// </summary>
public sealed record ContentVersionWithdrawn(
    ContentId ContentId, string Slug, ContentVersionId VersionId, string Language, DateTimeOffset OccurredAt) : IDomainEvent;
