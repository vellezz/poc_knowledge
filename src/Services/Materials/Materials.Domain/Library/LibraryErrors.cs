using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library;

public static class LibraryErrors
{
    public static readonly Failure UnknownContent =
        Failure.Conflict("unknown_content", "Materiał albo wersja nie istnieje, nie była opublikowana albo została usunięta.");

    public static readonly Failure UnknownCourse =
        Failure.Conflict("unknown_course", "Kurs nie istnieje, nie był opublikowany albo został usunięty.");

    public static readonly Failure NotInExperience =
        Failure.Conflict("not_in_experience", "Materiał nie jest dostępny w experience czytelnika.");

    public static readonly Failure InvalidUserId =
        Failure.Validation(new ValidationError("invalid_value", $"Identyfikator użytkownika ma od 1 do {UserId.MaxLength} znaków."));

    public static readonly Failure RatingOutOfRange =
        Failure.Validation(new ValidationError("out_of_range", "Ocena jest spoza dozwolonego zakresu."));

    public static readonly Failure ProgressOutOfRange =
        Failure.Validation(new ValidationError("out_of_range", "Postęp, pozycja albo czas są spoza dozwolonego zakresu."));

    public static readonly Failure VersionOfAnotherContent =
        Failure.Conflict("invalid_value", "Wersja nie należy do wskazanego materiału.");
}
