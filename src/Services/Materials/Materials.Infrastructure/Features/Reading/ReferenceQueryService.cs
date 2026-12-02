using System.Linq.Expressions;
using Materials.Application.Common;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.FindWhereUsed;
using Materials.Domain.Common;
using Materials.Domain.Markup;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>
/// Zapytanie w drugą stronę. Czytelnik: opublikowane materiały widoczne dla niego, których opublikowana wersja wskazuje
/// kod (opcjonalnie z rolą). Panel: wszystkie wersje (dowolny stan, język, experience) nieusuniętych materiałów, które
/// kod wskazują — ze spisu odwołań albo, dla mediów, ze spisu mediów. Kod quizu, ćwiczenia, testu, narzędzia i medium
/// to base62 (D19); kod materiału i pojęcia — tekst.
/// </summary>
public sealed class ReferenceQueryService(MaterialsReadDbContext db, ContentReadService contents, ReaderDictionary dictionary)
{
    public const string MediaKind = "media";
    private const int MaxTextCodeLength = 200;

    private sealed record Target(ReferenceKind? Kind, Guid? ExternalId, string? Code);

    public async Task<Result<Page<ContentSummary>>> FindAsync(
        ReaderContext reader, string? kind, string? code, string? role, string? cursor, int? limit, CancellationToken ct)
    {
        var target = ParseTarget(kind, code, allowMedia: false);
        if (!target.IsSuccess)
        {
            return target.Failure!;
        }

        ReferenceRole? roleFilter = null;
        if (role is not null)
        {
            if (!EnumText.TryParse<ReferenceRole>(role, out var parsedRole))
            {
                return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr role to checks albo suggests.");
            }

            roleFilter = parsedRole;
        }

        var page = ReaderListing.Parse(null, cursor, limit);
        if (!page.IsSuccess)
        {
            return page.Failure!;
        }

        var language = await dictionary.FindLanguageAsync(reader.Language, ct);
        if (!language.IsSuccess)
        {
            return language.Failure!;
        }

        var references = db.ContentVersionReferences.Where(Matches(target.Value));
        if (roleFilter is { } r)
        {
            references = references.Where(x => x.Role == r);
        }

        var versions = db.VisibleContentVersions(reader).Where(v => references.Any(x => x.VersionId == v.Id));
        return await contents.PageAsync(versions, page.Value, language.Value, ct);
    }

    public async Task<Result<IReadOnlyList<WhereUsedItem>>> WhereUsedAsync(string? kind, string? code, CancellationToken ct)
    {
        var target = ParseTarget(kind, code, allowMedia: true);
        if (!target.IsSuccess)
        {
            return target.Failure!;
        }

        List<WhereUsedItem> items;
        if (target.Value.Kind is null)
        {
            var mediaId = target.Value.ExternalId!.Value;
            var rows = await (
                    from m in db.ContentVersionMedia
                    where m.MediaId == mediaId
                    join v in db.ContentVersions on m.VersionId equals v.Id
                    join c in db.Contents on v.ContentId equals c.Id
                    select new { v.ContentId, c.Slug, m.VersionId, v.Language, v.VersionNo, v.State })
                .Distinct()
                .ToListAsync(ct);
            items = [.. rows
                .OrderBy(r => r.Slug, StringComparer.Ordinal).ThenBy(r => r.Language, StringComparer.Ordinal).ThenBy(r => r.VersionNo)
                .Select(r => new WhereUsedItem(r.ContentId, r.Slug, r.VersionId, r.Language, EnumText.ToText(r.State), EnumText.ToText(ReferencePlacement.Body)))];
        }
        else
        {
            var rows = await (
                    from r in db.ContentVersionReferences.Where(Matches(target.Value))
                    join v in db.ContentVersions on r.VersionId equals v.Id
                    join c in db.Contents on v.ContentId equals c.Id
                    select new { v.ContentId, c.Slug, r.VersionId, v.Language, v.VersionNo, v.State, r.Placement })
                .Distinct()
                .ToListAsync(ct);
            items = [.. rows
                .OrderBy(r => r.Slug, StringComparer.Ordinal).ThenBy(r => r.Language, StringComparer.Ordinal).ThenBy(r => r.VersionNo).ThenBy(r => r.Placement)
                .Select(r => new WhereUsedItem(r.ContentId, r.Slug, r.VersionId, r.Language, EnumText.ToText(r.State), EnumText.ToText(r.Placement)))];
        }

        return items;
    }

    /// <summary>Wiersz spisu odwołań wskazujący cel: rodzaj i GUID (rodzaje zewnętrzne) albo kod tekstowy (<c>content|term</c>).</summary>
    private static Expression<Func<ContentVersionReferenceRow, bool>> Matches(Target target)
    {
        var kind = target.Kind!.Value;
        if (target.ExternalId is { } id)
        {
            return r => r.Kind == kind && r.ExternalId == id;
        }

        var code = target.Code;
        return r => r.Kind == kind && r.Code == code;
    }

    /// <summary>Rodzaj i kod: base62 dla rodzajów zewnętrznych i mediów (<see cref="Target.Kind"/> = null), tekst dla <c>content|term</c>.</summary>
    private static Result<Target> ParseTarget(string? kind, string? code, bool allowMedia)
    {
        var isMedia = allowMedia && kind == MediaKind;
        if (!isMedia && !EnumText.TryParse<ReferenceKind>(kind, out _))
        {
            return Failure.BadRequest(CatalogErrors.InvalidParameter,
                allowMedia ? "Parametr kind to quiz, exercise, test, tool, content, term albo media." : "Parametr kind to quiz, exercise, test, tool, content albo term.");
        }

        if (string.IsNullOrEmpty(code))
        {
            return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr code jest wymagany.");
        }

        ReferenceKind? referenceKind = isMedia ? null : EnumText.Parse<ReferenceKind>(kind!);
        if (referenceKind is ReferenceKind.Content or ReferenceKind.Term)
        {
            return code.Length > MaxTextCodeLength
                ? Failure.BadRequest(CatalogErrors.InvalidParameter, $"Parametr code może mieć najwyżej {MaxTextCodeLength} znaków.")
                : new Target(referenceKind, null, code);
        }

        return ExternalId.TryParse(code, out var id)
            ? new Target(referenceKind, id, null)
            : Failure.BadRequest(CatalogErrors.InvalidCode, $"Kod '{code}' nie jest identyfikatorem base62 ({ExternalId.Length} znaki).");
    }
}
