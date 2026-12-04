namespace Materials.Application.Features.Reading.FindWhereUsed;

public sealed record WhereUsedItem(Guid ContentId, string Slug, Guid VersionId, string Language, string State, string Placement);
