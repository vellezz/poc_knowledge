namespace Materials.Application.Features.Reading.ListPublishedCourses;

public sealed record CourseListQuery(string? Tag, string? Level, string? AgeBand, string? Sort, string? Cursor, int? Limit);
