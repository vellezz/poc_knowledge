namespace Materials.Application.Features.Reading.ListPublishedCourses;

/// <summary>Filtry listy kursów (<c>GET /v1/catalog/courses</c>).</summary>
public sealed record CourseListQuery(string? Tag, string? Level, string? AgeBand, string? Sort, string? Cursor, int? Limit);
