using Materials.Catalog.Application.Features.Reading;

namespace Materials.Catalog.Application.Ports;

/// <summary>
/// Odczyty czytelnika dla innych kontekstów (np. listy „moje” Aktywności składane w <c>ContextMap</c>): widoczność materiałów
/// i kursów dla experience i języka żądania, lekcje wersji kursów i słownik języków.
/// </summary>
public interface IReaderCatalog
{
    /// <summary>Czy kod języka istnieje w słowniku (dla odczytów składanych poza modułem, które same nie sprawdzają języka).</summary>
    Task<bool> LanguageExistsAsync(string code, CancellationToken ct);

    /// <summary>Streszczenia widocznych materiałów o podanych identyfikatorach; niewidoczne i nieznane są pomijane.</summary>
    Task<IReadOnlyDictionary<Guid, ContentSummary>> GetContentSummariesAsync(
        IReadOnlyCollection<Guid> ids, string experience, string language, CancellationToken ct);

    /// <summary>Streszczenia widocznych kursów o podanych identyfikatorach; niewidoczne i nieznane są pomijane.</summary>
    Task<IReadOnlyDictionary<Guid, CourseSummary>> GetCourseSummariesAsync(
        IReadOnlyCollection<Guid> courseIds, string experience, string language, CancellationToken ct);

    /// <summary>Lekcje podanych wersji kursów (w dowolnym stanie) w kolejności modułów i lekcji, bez sprawdzania widoczności.</summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlyList<LessonRef>>> GetLessonsByVersionIdsAsync(
        IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct);
}
