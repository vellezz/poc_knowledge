namespace Materials.Application.Features.CourseVersions.GetCourseVersion;

/// <summary>A lesson with what the editor has to see of its content: the titles and which languages are ready.</summary>
public sealed record LessonDto(Guid Id, Guid ContentId, int Order, string Type, IReadOnlyList<LessonVersionDto> Versions);

public sealed record LessonVersionDto(string Language, int VersionNo, string State, string Title);
