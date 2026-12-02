namespace Materials.Application.Features.Reading.ListPublishedContents;

public sealed record ContentListQuery(string? Type, string? Tag, string? Level, string? AgeBand, string? Sort, string? Cursor, int? Limit);
