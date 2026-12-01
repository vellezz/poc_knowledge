using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.Versions;
using Materials.Catalog.Domain.Model;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Application.Contents;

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
        var parsed = AdminListing.Parse(state, language, q, cursor, limit);
        if (!parsed.IsSuccess)
        {
            return parsed.Failure!;
        }

        var filter = parsed.Value;
        var query = db.Contents.AsNoTracking();
        if (filter.State is not null || filter.Language is not null)
        {
            query = query.Where(c => c.Versions.Any(v =>
                (filter.State == null || v.State == filter.State) && (filter.Language == null || v.Language == filter.Language)));
        }

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            query = query.Where(c => c.Slug.Contains(filter.Q) || c.Versions.Any(v => v.Title.Contains(filter.Q)));
        }

        var (page, next) = await AdminListing.PageAsync(AdminListing.Ordered(query, filter), filter.Take, ct);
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
        return new Page<ContentListItem>(items, next);
    }

    private static Failure SlugTaken(string slug) => Failure.Conflict(CatalogErrors.SlugTaken, $"Slug '{slug}' jest już zajęty.");
}
