using Materials.Application.Features.Reading;
using Materials.Domain.Codes;
using Materials.Infrastructure.Persistence.Read;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>Tagi wersji z nazwami w języku żądania; tag bez wiersza w tym języku jest pomijany. Jedno zapytanie na stronę.</summary>
internal static class ReaderTags
{
    public static async Task<Dictionary<Guid, IReadOnlyList<TagDto>>> ForContentVersionsAsync(
        MaterialsReadDbContext db, IReadOnlyList<Guid> versionIds, LanguageCode language, CancellationToken ct)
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
        MaterialsReadDbContext db, IReadOnlyList<Guid> versionIds, LanguageCode language, CancellationToken ct)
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
