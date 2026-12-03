namespace Materials.Application.Features.Reading.ListPublishedCourses;

public sealed record CourseListFilter(string? Tag, string? Level, string? AgeBand, string? Sort, string? Cursor, int? Limit);
