using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library;

public static class LibraryErrors
{
    public static readonly Failure UnknownContent =
        Failure.Conflict("unknown_content", "Materiał albo wersja nie istnieje, nie była opublikowana albo została usunięta.");

    public static readonly Failure NotInExperience =
        Failure.Conflict("not_in_experience", "Materiał nie jest dostępny w experience czytelnika.");

    public static readonly Failure RatingOutOfRange =
        Failure.Validation(new ValidationError("out_of_range", "Ocena jest spoza dozwolonego zakresu."));

    public static readonly Failure ProgressOutOfRange =
        Failure.Validation(new ValidationError("out_of_range", "Postęp, pozycja albo czas są spoza dozwolonego zakresu."));

    public static readonly Failure VersionOfAnotherContent =
        Failure.Conflict("invalid_value", "Wersja nie należy do wskazanego materiału.");
}
