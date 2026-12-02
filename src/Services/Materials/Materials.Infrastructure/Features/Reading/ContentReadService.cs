using System.Linq.Expressions;
using System.Text.Json;
using Materials.Application.Common;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.GetOfflinePackage;
using Materials.Application.Features.Reading.ListPublishedContents;
using Materials.Domain.Common;
using Materials.Domain.Markup;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>
/// Odczyt materiałów dla czytelnika: lista, szczegóły, paczka offline, pobranie wielu naraz. Każde zapytanie zaczyna się
/// od <see cref="Visibility.VisibleContentVersions"/>; niewidoczny materiał to 404 w szczegółach i pominięcie gdzie indziej.
/// Strona listy to stała liczba zapytań: strona wersji i jedno zapytanie o tagi wszystkich jej pozycji.
/// </summary>
public sealed class ContentReadService(MaterialsReadDbContext db, ReaderDictionary dictionary)
{
    public const int MaxBatchSize = 100;

    public async Task<Result<Page<ContentSummary>>> ListAsync(ReaderContext reader, ContentListQuery query, CancellationToken ct)
    {
        var language = await dictionary.FindLanguageAsync(reader.Language, ct);
        if (!language.IsSuccess)
        {
            return language.Failure!;
        }

        ContentType? type = null;
        if (query.Type is not null)
        {
            if (!EnumText.TryParse<ContentType>(query.Type, out var parsed))
            {
                return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr type to article, lesson, audio albo video.");
            }

            type = parsed;
        }

        var page = ReaderListing.Parse(query.Sort, query.Cursor, query.Limit);
        if (!page.IsSuccess)
        {
            return page.Failure!;
        }

        var versions = db.VisibleContentVersions(reader);
        if (type is { } t)
        {
            versions = from v in versions
                       join c in db.Contents on v.ContentId equals c.Id
                       where c.Type == t
                       select v;
        }

        if (query.Tag is { } tag)
        {
            versions = versions.Where(v => db.ContentVersionTags.Any(x => x.VersionId == v.Id && x.TagCode == tag));
        }

        if (query.Level is { } level)
        {
            versions = versions.Where(v => v.Level == level);
        }

        if (query.AgeBand is { } ageBand)
        {
            versions = versions.Where(v => v.AgeBand == ageBand);
        }

        return await PageAsync(versions, page.Value, language.Value, ct);
    }

    /// <summary>Strona widocznych wersji (już przefiltrowanych) w porządku i od pozycji z <paramref name="page"/>.</summary>
    internal async Task<Page<ContentSummary>> PageAsync(IQueryable<ContentVersionRow> versions, ReaderPage page, LanguageRow language, CancellationToken ct)
    {
        var titleKeys = page.Sort == ReaderSort.Title ? ReaderListing.TitleKeys(db, TitleSource.ContentVersions, language.Collation) : null;
        var rows = await ReaderListing.Ordered(versions, page, titleKeys).Take(page.Take + 1)
            .Join(db.Contents, v => v.ContentId, c => c.Id, SummaryProjection.Projection)
            .ToListAsync(ct);
        var shown = rows.Take(page.Take).ToList();
        var summaries = await SummariesAsync(shown, language.Code, ct);
        var next = rows.Count > page.Take
            ? ReaderListing.CursorAfter(page.Sort, shown[^1].PublishedAt, shown[^1].Title, shown[^1].VersionId)
            : null;
        return new Page<ContentSummary>(summaries, next);
    }

    /// <summary>Czy kod języka istnieje w słowniku (dla odczytów składanych poza modułem, które same nie sprawdzają języka).</summary>
    public async Task<bool> LanguageExistsAsync(string code, CancellationToken ct)
        => (await dictionary.FindLanguageAsync(code, ct)).IsSuccess;

    /// <summary>
    /// Streszczenia widocznych materiałów o podanych identyfikatorach (dla innych modułów, np. wyszukiwania i aktywności).
    /// Niewidoczne i nieznane identyfikatory są pomijane; nieznany język daje pusty wynik.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, ContentSummary>> GetSummariesByIdsAsync(
        IReadOnlyCollection<Guid> ids, string experience, string language, CancellationToken ct)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, ContentSummary>();
        }

        var wanted = ids.Distinct().ToList();
        var rows = await db.VisibleContentVersions(new ReaderContext(experience, language, null))
            .Where(v => wanted.Contains(v.ContentId))
            .Join(db.Contents, v => v.ContentId, c => c.Id, SummaryProjection.Projection)
            .ToListAsync(ct);
        var summaries = await SummariesAsync(rows, language, ct);
        return summaries.ToDictionary(s => s.Id);
    }

    /// <summary>
    /// Wiele materiałów naraz, w kolejności żądania (najpierw identyfikatory, potem slugi), bez powtórzeń;
    /// nieznane i niewidoczne są pomijane. Najwyżej <see cref="MaxBatchSize"/> pozycji łącznie.
    /// </summary>
    public async Task<Result<IReadOnlyList<ContentSummary>>> BatchAsync(
        ReaderContext reader, IReadOnlyList<Guid>? ids, IReadOnlyList<string>? slugs, CancellationToken ct)
    {
        ids ??= [];
        slugs ??= [];
        if (ids.Count + slugs.Count > MaxBatchSize)
        {
            return Failure.BadRequest(CatalogErrors.InvalidParameter, $"Można pobrać najwyżej {MaxBatchSize} materiałów naraz (ids i slugs łącznie).");
        }

        var language = await dictionary.FindLanguageAsync(reader.Language, ct);
        if (!language.IsSuccess)
        {
            return language.Failure!;
        }

        if (ids.Count + slugs.Count == 0)
        {
            return Result<IReadOnlyList<ContentSummary>>.Success([]);
        }

        var wantedIds = ids.Distinct().ToList();
        var wantedSlugs = slugs.Where(s => !string.IsNullOrEmpty(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var rows = await db.VisibleContentVersions(reader)
            .Join(db.Contents.Where(c => wantedIds.Contains(c.Id) || wantedSlugs.Contains(c.Slug)), v => v.ContentId, c => c.Id, SummaryProjection.Projection)
            .ToListAsync(ct);
        var summaries = await SummariesAsync(rows, reader.Language, ct);

        var byId = summaries.ToDictionary(s => s.Id);
        var bySlug = summaries.ToDictionary(s => s.Slug, StringComparer.OrdinalIgnoreCase);
        var ordered = new List<ContentSummary>();
        var added = new HashSet<Guid>();
        foreach (var summary in ids.Select(id => byId.GetValueOrDefault(id)).Concat(slugs.Select(s => s is null ? null : bySlug.GetValueOrDefault(s))))
        {
            if (summary is not null && added.Add(summary.Id))
            {
                ordered.Add(summary);
            }
        }

        return ordered;
    }

    public async Task<Result<ContentDetail>> GetAsync(ReaderContext reader, string slug, CancellationToken ct)
    {
        var language = await dictionary.FindLanguageAsync(reader.Language, ct);
        if (!language.IsSuccess)
        {
            return language.Failure!;
        }

        var row = await FindAsync(reader, slug, ct);
        if (row is null)
        {
            return NotFound(slug);
        }

        return (await DetailAsync(row, reader.Language, ct)).Detail;
    }

    /// <summary>Paczka offline. Niewidoczny materiał to 404 (przed sprawdzeniem zgody); bez <c>AllowOffline</c> — 409.</summary>
    public async Task<Result<OfflinePackage>> GetOfflineAsync(ReaderContext reader, string slug, CancellationToken ct)
    {
        var language = await dictionary.FindLanguageAsync(reader.Language, ct);
        if (!language.IsSuccess)
        {
            return language.Failure!;
        }

        var row = await FindAsync(reader, slug, ct);
        if (row is null)
        {
            return NotFound(slug);
        }

        if (!row.Summary.AllowOffline)
        {
            return Failure.Conflict(CatalogErrors.OfflineNotAllowed, "Ten materiał nie jest dostępny do pobrania offline.");
        }

        var (detail, photoMediaIds) = await DetailAsync(row, reader.Language, ct);
        var media = detail.MediaCodes.Concat(photoMediaIds.Select(ExternalId.Format)).Distinct(StringComparer.Ordinal).ToList();
        return new OfflinePackage(detail, media, row.OfflineSizeBytes ?? 0);
    }

    private static Failure NotFound(string slug) => Failure.NotFound($"Materiał '{slug}' nie istnieje.");

    private sealed record DetailProjection(
        SummaryProjection Summary, int BodySchemaVersion, string BodyJson, int? CompletionPercent, int? CompletionMinSec, long? OfflineSizeBytes);

    private Task<DetailProjection?> FindAsync(ReaderContext reader, string slug, CancellationToken ct)
        => (from v in db.VisibleContentVersions(reader)
            join c in db.Contents on v.ContentId equals c.Id
            where c.Slug == slug
            select new DetailProjection(
                new SummaryProjection(v.ContentId, c.Slug, c.Type, v.Id, v.Language, v.Title, v.Summary, v.DurationSec,
                    v.Level, v.AgeBand, v.PublishedAt!.Value, v.MinAppVersion, v.AllowOffline),
                v.BodySchemaVersion, v.BodyJson, v.CompletionPercent, v.CompletionMinSec, v.OfflineSizeBytes))
            .SingleOrDefaultAsync(ct);

    /// <summary>Szczegóły opublikowanej wersji; zwraca też zdjęcia osób z podpisu (do paczki offline).</summary>
    private async Task<(ContentDetail Detail, IReadOnlyList<Guid> PhotoMediaIds)> DetailAsync(DetailProjection row, string language, CancellationToken ct)
    {
        var versionId = row.Summary.VersionId;
        var summary = (await SummariesAsync([row.Summary], language, ct)).Single();

        var persons = await (
                from p in db.ContentVersionPeople.AsNoTracking()
                where p.VersionId == versionId
                join person in db.People.AsNoTracking().Where(x => x.Language == language) on p.PersonCode equals person.Code
                orderby p.Order
                select new { person.Code, person.Name, person.Title, person.Bio, person.PhotoMediaId, p.Role })
            .ToListAsync(ct);

        var sources = await db.ContentVersionSources.AsNoTracking()
            .Where(s => s.VersionId == versionId).OrderBy(s => s.Order)
            .Select(s => new SourceDto(s.Code, s.Text, s.Url, s.Doi))
            .ToListAsync(ct);

        var followUps = await db.ContentVersionFollowUps.AsNoTracking()
            .Where(f => f.VersionId == versionId).OrderBy(f => f.Order)
            .Select(f => new { f.Kind, f.ExternalId, f.Label, f.Role })
            .ToListAsync(ct);

        var termCodes = db.ContentVersionReferences
            .Where(r => r.VersionId == versionId && r.Kind == ReferenceKind.Term && r.Code != null)
            .Select(r => r.Code!);
        var terms = await db.Terms.AsNoTracking()
            .Where(t => t.Language == language && termCodes.Contains(t.Code))
            .OrderBy(t => t.Code)
            .Select(t => new TermDto(t.Code, t.Name, t.Definition))
            .ToListAsync(ct);

        var requiredQuizIds = await db.ContentVersionReferences.AsNoTracking()
            .Where(r => r.VersionId == versionId && r.Kind == ReferenceKind.Quiz && r.RequiredForCompletion && r.ExternalId != null)
            .Select(r => r.ExternalId!.Value)
            .Distinct()
            .ToListAsync(ct);

        var mediaIds = await db.ContentVersionMedia.AsNoTracking()
            .Where(m => m.VersionId == versionId)
            .Select(m => m.MediaId)
            .ToListAsync(ct);

        using var body = JsonDocument.Parse(row.BodyJson);
        var detail = new ContentDetail(
            summary,
            row.BodySchemaVersion,
            body.RootElement.Clone(),
            [.. persons.Select(p => new PersonDto(p.Code, p.Name, p.Title, p.Bio,
                p.PhotoMediaId is { } photo ? ExternalId.Format(photo) : null, EnumText.ToText(p.Role)))],
            sources,
            [.. followUps.Select(f => new FollowUpDto(EnumText.ToText(f.Kind), ExternalId.Format(f.ExternalId), f.Label, EnumText.ToText(f.Role)))],
            terms,
            new CompletionDto(row.CompletionPercent, row.CompletionMinSec,
                [.. requiredQuizIds.Select(ExternalId.Format).Order(StringComparer.Ordinal)]),
            [.. mediaIds.Select(ExternalId.Format).Order(StringComparer.Ordinal)]);
        return (detail, [.. persons.Where(p => p.PhotoMediaId is not null).Select(p => p.PhotoMediaId!.Value)]);
    }

    /// <summary>Streszczenia wierszy w ich kolejności, z tagami w języku żądania pobranymi jednym zapytaniem dla wszystkich.</summary>
    internal async Task<IReadOnlyList<ContentSummary>> SummariesAsync(IReadOnlyList<SummaryProjection> rows, string language, CancellationToken ct)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var tags = await ReaderTags.ForContentVersionsAsync(db, [.. rows.Select(r => r.VersionId)], language, ct);
        return [.. rows.Select(r => r.ToSummary(tags.GetValueOrDefault(r.VersionId) ?? []))];
    }
}

/// <summary>Kolumny streszczenia materiału czytane z opublikowanej wersji (bez tagów, które dochodzą osobnym zapytaniem).</summary>
internal sealed record SummaryProjection(
    Guid ContentId, string Slug, ContentType Type, Guid VersionId, string Language, string Title, string? Summary,
    int? DurationSec, string? Level, string? AgeBand, DateTimeOffset PublishedAt, string? MinAppVersion, bool AllowOffline)
{
    /// <summary>Wynik złączenia wersji z jej materiałem (<c>ContentId</c> = <c>Id</c>).</summary>
    public static readonly Expression<Func<ContentVersionRow, ContentRow, SummaryProjection>> Projection = (v, c) => new SummaryProjection(
        v.ContentId, c.Slug, c.Type, v.Id, v.Language, v.Title, v.Summary, v.DurationSec,
        v.Level, v.AgeBand, v.PublishedAt!.Value, v.MinAppVersion, v.AllowOffline);

    public ContentSummary ToSummary(IReadOnlyList<TagDto> tags) => new(
        ContentId, Slug, EnumText.ToText(Type), VersionId, Language, Title, Summary, DurationSec, Level, AgeBand,
        tags, PublishedAt, MinAppVersion, AllowOffline);
}

/// <summary>Tagi wersji z nazwami w języku żądania; tag bez wiersza w tym języku jest pomijany. Jedno zapytanie na stronę.</summary>
internal static class ReaderTags
{
    public static async Task<Dictionary<Guid, IReadOnlyList<TagDto>>> ForContentVersionsAsync(
        MaterialsReadDbContext db, IReadOnlyList<Guid> versionIds, string language, CancellationToken ct)
    {
        var rows = await (
                from t in db.ContentVersionTags.AsNoTracking()
                where versionIds.Contains(t.VersionId)
                join tag in db.Tags.AsNoTracking().Where(x => x.Language == language) on t.TagCode equals tag.Code
                select new { t.VersionId, tag.Code, tag.Name })
            .ToListAsync(ct);
        return Group(rows.Select(r => (r.VersionId, new TagDto(r.Code, r.Name))));
    }

    public static async Task<Dictionary<Guid, IReadOnlyList<TagDto>>> ForCourseVersionsAsync(
        MaterialsReadDbContext db, IReadOnlyList<Guid> versionIds, string language, CancellationToken ct)
    {
        var rows = await (
                from t in db.CourseVersionTags.AsNoTracking()
                where versionIds.Contains(t.VersionId)
                join tag in db.Tags.AsNoTracking().Where(x => x.Language == language) on t.TagCode equals tag.Code
                select new { t.VersionId, tag.Code, tag.Name })
            .ToListAsync(ct);
        return Group(rows.Select(r => (r.VersionId, new TagDto(r.Code, r.Name))));
    }

    private static Dictionary<Guid, IReadOnlyList<TagDto>> Group(IEnumerable<(Guid VersionId, TagDto Tag)> rows)
        => rows.GroupBy(r => r.VersionId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<TagDto>)[.. g.Select(r => r.Tag).OrderBy(t => t.Code, StringComparer.Ordinal)]);
}
