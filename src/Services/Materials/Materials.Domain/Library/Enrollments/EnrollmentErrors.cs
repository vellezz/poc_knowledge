using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Enrollments;

/// <summary>Porażki zapisu na kurs; kod jest powodem pominięcia zdarzenia klienta.</summary>
public static class EnrollmentErrors
{
    /// <summary>Wersja kursu nieznana, nigdy nieopublikowana, z usuniętego kursu albo innego kursu niż wskazany.</summary>
    public static readonly Failure UnknownCourse =
        Failure.Conflict("unknown_course", "Kurs albo wersja kursu nie istnieje, nie była opublikowana albo należy do innego kursu.");

    /// <summary>Otwarcie lekcji kursu, na który użytkownik nie jest zapisany.</summary>
    public static readonly Failure NotEnrolled = Failure.Conflict("not_enrolled", "Użytkownik nie jest zapisany na kurs.");

    /// <summary>Lekcja nie należy do wersji kursu, na którą użytkownik jest zapisany.</summary>
    public static readonly Failure UnknownLesson = Failure.Conflict("unknown_lesson", "Lekcja nie należy do wersji kursu z zapisu.");
}
