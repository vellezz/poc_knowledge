using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Enrollments;

public static class EnrollmentErrors
{
    public static readonly Failure UnknownCourse =
        Failure.Conflict("unknown_course", "Kurs albo wersja kursu nie istnieje, nie była opublikowana albo należy do innego kursu.");

    public static readonly Failure NotEnrolled = Failure.Conflict("not_enrolled", "Użytkownik nie jest zapisany na kurs.");

    public static readonly Failure UnknownLesson = Failure.Conflict("unknown_lesson", "Lekcja nie należy do wersji kursu z zapisu.");
}
