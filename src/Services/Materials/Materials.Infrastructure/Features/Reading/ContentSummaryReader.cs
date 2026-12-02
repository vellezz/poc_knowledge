using Materials.Application.Features.Reading;
using Materials.Application.Paging;
using Materials.Domain.Codes;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>
/// Streszczenia widocznych materiałów — projekcja wspólna dla handlerów, które pokazują materiały czytelnikowi (listy,
/// odwołania, synchronizacja, wyszukiwanie, kursy, listy „moje”). Każdy zbiór zaczyna się od
/// <see cref="Visibility.VisibleContentVersions"/>; tagi strony dochodzą jednym zapytaniem.
/// </summary>
internal sealed class ContentSummaryReader(MaterialsReadDbContext db)
{
    /// <summary>Strona widocznych wersji (już przefiltrowanych) w porządku i od pozycji z <paramref name="page"/>.</summary>
    public async Task<Page<ContentSummary>> PageAsync(
        IQueryable<ContentVersionRow> versions, ReaderPage page, ReaderContext reader, CancellationToken ct)
    {
        var titleKeys = page.Sort == ReaderSort.Title ? ReaderListing.TitleKeys(db, TitleSource.ContentVersions, reader.Collation) : null;
        var rows = await ReaderListing.Ordered(versions, page, titleKeys).Take(page.Take + 1)
            .Join(db.Contents, v => v.ContentId, c => c.Id, SummaryProjection.Projection)
            .ToListAsync(ct);
        var shown = rows.Take(page.Take).ToList();
        var summaries = await SummariesAsync(shown, reader.Language, ct);
        var next = rows.Count > page.Take
            ? ReaderListing.CursorAfter(page.Sort, shown[^1].PublishedAt, shown[^1].Title, shown[^1].VersionId)
            : null;
        return new Page<ContentSummary>(summaries, next);
    }

    /// <summary>Streszczenia widocznych materiałów o podanych identyfikatorach; niewidoczne i nieznane są pomijane.</summary>
    public async Task<IReadOnlyDictionary<Guid, ContentSummary>> ByIdsAsync(
        IReadOnlyCollection<Guid> ids, ReaderContext reader, CancellationToken ct)
    {
        if (ids.Count == 0) return new Dictionary<Guid, ContentSummary>();
        var wanted = ids.Distinct().ToList();
        var rows = await db.VisibleContentVersions(reader)
            .Where(v => wanted.Contains(v.ContentId))
            .Join(db.Contents, v => v.ContentId, c => c.Id, SummaryProjection.Projection)
            .ToListAsync(ct);
        return (await SummariesAsync(rows, reader.Language, ct)).ToDictionary(s => s.Id);
    }

    /// <summary>Streszczenia wierszy w ich kolejności, z tagami w języku żądania pobranymi jednym zapytaniem dla wszystkich.</summary>
    public async Task<IReadOnlyList<ContentSummary>> SummariesAsync(IReadOnlyList<SummaryProjection> rows, LanguageCode language, CancellationToken ct)
    {
        if (rows.Count == 0) return [];
        var tags = await ReaderTags.ForContentVersionsAsync(db, [.. rows.Select(r => r.VersionId)], language, ct);
        return [.. rows.Select(r => r.ToSummary(tags.GetValueOrDefault(r.VersionId) ?? []))];
    }
}
