namespace Materials.Application.Features.Reading.ListPublishedContents;

public sealed record ContentListFilter(string? Type, string? Tag, string? Level, string? AgeBand, string? Sort, string? Cursor, int? Limit);
