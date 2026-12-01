using Materials.Catalog.Application.Features.Reading;
using Materials.Catalog.Application.Ports;

namespace Materials.Catalog.Infrastructure.Queries.Reading;

/// <summary><see cref="IReaderCatalog"/> nad serwisami odczytu czytelnika (te same zapytania co w endpointach czytelnika).</summary>
internal sealed class ReaderCatalog(ContentReadService contents, CourseReadService courses) : IReaderCatalog
{
    public Task<bool> LanguageExistsAsync(string code, CancellationToken ct) => contents.LanguageExistsAsync(code, ct);

    public Task<IReadOnlyDictionary<Guid, ContentSummary>> GetContentSummariesAsync(
        IReadOnlyCollection<Guid> ids, string experience, string language, CancellationToken ct)
        => contents.GetSummariesByIdsAsync(ids, experience, language, ct);

    public Task<IReadOnlyDictionary<Guid, CourseSummary>> GetCourseSummariesAsync(
        IReadOnlyCollection<Guid> courseIds, string experience, string language, CancellationToken ct)
        => courses.GetSummariesByIdsAsync(courseIds, experience, language, ct);

    public Task<IReadOnlyDictionary<Guid, IReadOnlyList<LessonRef>>> GetLessonsByVersionIdsAsync(
        IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct)
        => courses.GetLessonsByVersionIdsAsync(courseVersionIds, ct);
}
