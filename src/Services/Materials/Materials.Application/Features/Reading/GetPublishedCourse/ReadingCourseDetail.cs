using System.Text.Json;

namespace Materials.Application.Features.Reading.GetPublishedCourse;

public sealed record ReadingCourseDetail(CourseSummary Summary, int BodySchemaVersion, JsonElement Body,
    IReadOnlyList<ReadingCourseModuleDto> Modules, IReadOnlyList<ReadingTermDto> Terms, IReadOnlyList<string> MediaCodes);
