using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;

namespace Materials.Domain.Courses;

public static class CourseErrors
{
    public static Failure NotFound(Guid courseId) => Failure.NotFound($"Kurs {courseId} nie istnieje.");

    public static Failure NotInBin(Guid courseId) => Failure.NotFound($"Kursu {courseId} nie ma w koszu.");
}
