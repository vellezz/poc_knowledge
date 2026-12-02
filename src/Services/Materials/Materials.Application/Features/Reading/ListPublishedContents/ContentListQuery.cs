namespace Materials.Application.Features.Reading.ListPublishedContents;

/// <summary>Filtry listy materiałów (<c>GET /v1/catalog/contents</c>).</summary>
public sealed record ContentListQuery(string? Type, string? Tag, string? Level, string? AgeBand, string? Sort, string? Cursor, int? Limit);
