using System.Text.Json;

namespace Materials.Catalog.Application.Reading;

/// <summary>
/// Kontekst odczytu czytelnika: experience z tokenu, język z <c>Accept-Language</c>, użytkownik z <c>sub</c> (jeśli jest).
/// Ustala go host raz na żądanie; moduł nie zagląda do HTTP.
/// </summary>
public sealed record ReaderContext(string Experience, string Language, string? UserId);

/// <summary>Materiał na liście: dane opublikowanej wersji w języku żądania (identyfikatory zewnętrzne jako base62, D19).</summary>
public sealed record ContentSummary(Guid Id, string Slug, string Type, Guid VersionId, string Language,
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    IReadOnlyList<TagDto> Tags, DateTimeOffset PublishedAt, string? MinAppVersion, bool AllowOffline);

/// <summary>Szczegóły materiału: bloki (<c>BodyJson</c>, nigdy markdown) i wszystko, co ekran składa wokół nich.</summary>
public sealed record ContentDetail(ContentSummary Summary, int BodySchemaVersion, JsonElement Body,
    IReadOnlyList<PersonDto> Persons, IReadOnlyList<SourceDto> Sources, IReadOnlyList<FollowUpDto> FollowUps,
    IReadOnlyList<TermDto> Terms, CompletionDto Completion, IReadOnlyList<string> MediaCodes);

/// <summary>Warunek ukończenia: próg czytania, minimalny czas i wymagane quizy (base62).</summary>
public sealed record CompletionDto(int? Percent, int? MinSec, IReadOnlyList<string> RequiredQuizCodes);

public sealed record TagDto(string Code, string Name);

/// <summary>Osoba z podpisu w języku żądania; <see cref="Role"/> to <c>author|reviewer</c>.</summary>
public sealed record PersonDto(string Code, string Name, string? Title, string? Bio, string? PhotoMediaCode, string Role);

public sealed record SourceDto(string Code, string Text, string? Url, string? Doi);

/// <summary>Pozycja „co dalej”: <see cref="Kind"/> to <c>quiz|exercise|test|tool</c>, <see cref="Code"/> to base62.</summary>
public sealed record FollowUpDto(string Kind, string Code, string? Label, string Role);

/// <summary>Pojęcie użyte w treści, z definicją w języku żądania.</summary>
public sealed record TermDto(string Code, string Name, string Definition);

/// <summary>Paczka offline: szczegóły, wszystkie pliki do pobrania (treść i zdjęcia osób) i rozmiar podany przez panel.</summary>
public sealed record OfflinePackage(ContentDetail Content, IReadOnlyList<string> MediaCodes, long SizeBytes);

/// <summary>Kurs na liście; <see cref="LessonCount"/> liczy tylko lekcje widoczne dla czytelnika.</summary>
public sealed record CourseSummary(Guid Id, string Slug, Guid CourseVersionId, string Language,
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    IReadOnlyList<TagDto> Tags, DateTimeOffset PublishedAt, int LessonCount);

/// <summary>Szczegóły kursu: moduły w kolejności, w nich widoczne lekcje (moduł bez widocznych lekcji jest pomijany).</summary>
public sealed record CourseDetail(CourseSummary Summary, IReadOnlyList<CourseModuleDto> Modules);

public sealed record CourseModuleDto(Guid Id, string Title, IReadOnlyList<CourseLessonDto> Lessons);

/// <summary>Lekcja wersji kursu: identyfikator <c>Lesson.Id</c> i materiał (bez streszczenia).</summary>
public sealed record LessonRef(Guid LessonId, Guid ContentId);

/// <summary>Lekcja: stały identyfikator <c>Lesson.Id</c> i materiał.</summary>
public sealed record CourseLessonDto(Guid LessonId, ContentSummary Content);

/// <summary>
/// Synchronizacja różnicowa: materiały widoczne teraz i opublikowane po tokenie, identyfikatory tych, które przestały
/// być widoczne, oraz token następnego wywołania (kontynuacja albo nowy punkt odniesienia).
/// </summary>
public sealed record SyncResult(IReadOnlyList<ContentSummary> Changed, IReadOnlyList<Guid> Removed, string Next);

/// <summary>Wersja używająca kodu (panel): dowolny stan, język i experience; <see cref="Placement"/> to <c>body|follow_up</c>.</summary>
public sealed record WhereUsedItem(Guid ContentId, string Slug, Guid VersionId, string Language, string State, string Placement);

/// <summary>Filtry listy materiałów (<c>GET /v1/contents</c>).</summary>
public sealed record ContentListQuery(string? Type, string? Tag, string? Level, string? AgeBand, string? Sort, string? Cursor, int? Limit);

/// <summary>Filtry listy kursów (<c>GET /v1/courses</c>).</summary>
public sealed record CourseListQuery(string? Tag, string? Level, string? AgeBand, string? Sort, string? Cursor, int? Limit);
