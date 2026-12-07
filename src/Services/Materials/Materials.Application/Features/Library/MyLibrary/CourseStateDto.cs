namespace Materials.Application.Features.Library.MyLibrary;

// What a reader has done with a course outside the enrollment (GET me/courses/{id}): a course has no progress, rating or checklist of its own.
public sealed record CourseStateDto(bool IsFavorite);
