using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Domain.ContentVersions.Events;

/// <summary>
/// Opublikowana wersja materiału przestała być dostępna: jawne wycofanie albo usunięcie materiału (D6). Zastąpienie
/// przez publikację nowszej wersji tego zdarzenia nie podnosi.
/// </summary>
public sealed record ContentVersionWithdrawn(
    ContentId ContentId, Slug Slug, ContentVersionId VersionId, LanguageCode Language, DateTimeOffset OccurredAt) : IDomainEvent;
