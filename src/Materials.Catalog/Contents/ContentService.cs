using System.Globalization;
using Materials.Catalog.Common;
using Materials.Catalog.Conversion;
using Materials.Catalog.Entities;
using Materials.Catalog.Versions;
using Materials.Shared.Paging;
using Materials.Shared.Results;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Contents;

/// <summary>Materiały w panelu: utworzenie, odczyt z listą wersji, lista stronicowana kursorem.</summary>
public sealed class ContentService(CatalogDbContext db, TimeProvider clock)
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;
    public const int MaxQueryLength = 200;
    private const string SlugIndex = "UQ_contx_contx_slug";

    public async Task<Result<Guid>> CreateAsync(string? slug, string? type, CancellationToken ct)
    {
        var errors = new List<ValidationError>();
        FieldRules.Code(errors, "slug", slug, FieldRules.SlugMaxLength);
        if (!EnumText.TryParse<ContentType>(type, out var contentType))
        {
            errors.Add(ValidationError.ForField("type", CatalogErrors.InvalidValue, "Typ to article, lesson, audio albo video."));
        }

        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

        // Slug jest unikalny także wśród materiałów usuniętych (indeks unikalny obejmuje wszystkie wiersze).
        if (await db.Contents.IgnoreQueryFilters().AnyAsync(c => c.Slug == slug, ct))
        {
            return SlugTaken(slug!);
        }

        var now = clock.GetUtcNow();
        var content = new Content { Id = Guid.CreateVersion7(), Slug = slug!, Type = contentType, CreatedAt = now, UpdatedAt = now };
        db.Contents.Add(content);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (SqlErrors.IsUniqueViolation(exception, SlugIndex))
        {
            return SlugTaken(slug!);
        }

        return content.Id;
    }

    public async Task<Result<ContentDetail>> GetAsync(Guid contentId, CancellationToken ct)
    {
        var content = await db.Contents.AsNoTracking().SingleOrDefaultAsync(c => c.Id == contentId, ct);
        if (content is null)
        {
            return Failure.NotFound($"Materiał {contentId} nie istnieje.");
        }

        var versions = await db.ContentVersions.AsNoTracking()
            .Where(v => v.ContentId == contentId)
            .OrderBy(v => v.Language).ThenByDescending(v => v.VersionNo)
            .ToListAsync(ct);
        var facts = versions.Select(v => new VersionFacts(v.Id, v.Language, v.VersionNo, v.State, v.IsMajorChange)).ToList();

        return new ContentDetail(
            content.Id, content.Slug, EnumText.ToText(content.Type), content.CreatedAt, content.UpdatedAt,
            [.. versions.Select(v => new ContentVersionSummary(
                v.Id, v.Language, v.VersionNo, EnumText.ToText(v.State), v.Title, v.IsMajorChange, v.PublishedAt, v.ReviewDueAt,
                v.SourceVersionId, StaleCheck.IsStale(v.SourceVersionId, facts)))]);
    }

    /// <summary>
    /// Lista od ostatnio zmienionych (<c>UpdatedAt</c> malejąco, remis po <c>Id</c>). Filtry: stan i język
    /// (materiał ma wersję spełniającą oba), <paramref name="q"/> w slugu albo w tytule którejkolwiek wersji.
    /// </summary>
    public async Task<Result<Page<ContentListItem>>> ListAsync(
        string? state, string? language, string? q, string? cursor, int? limit, CancellationToken ct)
    {
        if (!PageLimit.TryResolve(limit, DefaultLimit, MaxLimit, out var take))
        {
            return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr limit musi być dodatni.");
        }

        if (q?.Length > MaxQueryLength)
        {
            return Failure.BadRequest(CatalogErrors.InvalidParameter, $"Parametr q może mieć najwyżej {MaxQueryLength} znaków.");
        }

        VersionState? stateFilter = null;
        if (state is not null)
        {
            if (!EnumText.TryParse<VersionState>(state, out var parsed))
            {
                return Failure.BadRequest(CatalogErrors.InvalidParameter, $"Nieznany stan '{state}'.");
            }

            stateFilter = parsed;
        }

        var query = db.Contents.AsNoTracking();
        if (stateFilter is not null || language is not null)
        {
            query = query.Where(c => c.Versions.Any(v =>
                (stateFilter == null || v.State == stateFilter) && (language == null || v.Language == language)));
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            query = query.Where(c => c.Slug.Contains(q) || c.Versions.Any(v => v.Title.Contains(q)));
        }

        if (cursor is not null)
        {
            if (!Cursor.TryDecode(cursor, out var key, out var lastId)
                || !DateTimeOffset.TryParseExact(key, "O", CultureInfo.InvariantCulture, DateTimeStyles.None, out var lastUpdatedAt))
            {
                return Failure.BadRequest(CatalogErrors.InvalidCursor, "Kursor jest nieczytelny.");
            }

            query = query.Where(c => c.UpdatedAt < lastUpdatedAt || (c.UpdatedAt == lastUpdatedAt && c.Id.CompareTo(lastId) > 0));
        }

        var rows = await query.OrderByDescending(c => c.UpdatedAt).ThenBy(c => c.Id).Take(take + 1).ToListAsync(ct);
        var page = rows.Take(take).ToList();
        var ids = page.Select(c => c.Id).ToList();
        var versions = (await db.ContentVersions.AsNoTracking()
                .Where(v => ids.Contains(v.ContentId))
                .Select(v => new { v.ContentId, v.Id, v.Language, v.VersionNo, v.State, v.Title })
                .ToListAsync(ct))
            .ToLookup(v => v.ContentId);

        var items = page.Select(c => new ContentListItem(
            c.Id, c.Slug, EnumText.ToText(c.Type), c.CreatedAt, c.UpdatedAt,
            [.. versions[c.Id].OrderBy(v => v.Language).ThenByDescending(v => v.VersionNo)
                .Select(v => new ContentListVersion(v.Id, v.Language, v.VersionNo, EnumText.ToText(v.State), v.Title))])).ToList();
        var next = rows.Count > take ? Cursor.Encode(page[^1].UpdatedAt.ToString("O", CultureInfo.InvariantCulture), page[^1].Id) : null;
        return new Page<ContentListItem>(items, next);
    }

    private static Failure SlugTaken(string slug) => Failure.Conflict(CatalogErrors.SlugTaken, $"Slug '{slug}' jest już zajęty.");
}
