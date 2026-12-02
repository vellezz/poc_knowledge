namespace Materials.Application.Features.Reading.FindWhereUsed;

/// <summary>Wersja używająca kodu (panel): dowolny stan, język i experience; <see cref="Placement"/> to <c>body|follow_up</c>.</summary>
public sealed record WhereUsedItem(Guid ContentId, string Slug, Guid VersionId, string Language, string State, string Placement);
