using System.ComponentModel.DataAnnotations;

namespace Materials.Api.Requests;

/// <summary>
/// Zdarzenie w postaci z sieci: pola wymagane (<c>clientEventId</c>, <c>type</c>, <c>occurredAt</c>) są tu opcjonalne,
/// żeby brak dało się odróżnić od wartości domyślnej; pozostałe pola zależą od typu zdarzenia.
/// </summary>
/// <param name="ClientEventId">Identyfikator zdarzenia nadany przez klienta (idempotencja).</param>
/// <param name="Type">Typ zdarzenia.</param>
/// <param name="OccurredAt">Czas zdarzenia na urządzeniu.</param>
/// <param name="ContentId">Materiał.</param>
/// <param name="VersionId">Wersja materiału.</param>
/// <param name="ProgressPercent">Postęp czytania w procentach.</param>
/// <param name="Position">Pozycja w treści.</param>
/// <param name="TimeSpentSecDelta">Przyrost czasu spędzonego w sekundach.</param>
/// <param name="BlockId">Blok treści (lista kontrolna).</param>
/// <param name="ItemId">Pozycja listy kontrolnej.</param>
/// <param name="Done">Stan pozycji listy kontrolnej.</param>
/// <param name="Rating">Ocena materiału.</param>
/// <param name="CourseId">Kurs.</param>
/// <param name="CourseVersionId">Wersja kursu.</param>
/// <param name="LessonId">Lekcja kursu.</param>
public sealed record EventRequest(
    [property: Required] Guid? ClientEventId, [property: Required] string? Type, [property: Required] DateTimeOffset? OccurredAt,
    Guid? ContentId = null, Guid? VersionId = null, int? ProgressPercent = null, int? Position = null, int? TimeSpentSecDelta = null,
    string? BlockId = null, string? ItemId = null, bool? Done = null, int? Rating = null,
    Guid? CourseId = null, Guid? CourseVersionId = null, Guid? LessonId = null);
