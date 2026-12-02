using Materials.Application.Features.Reading;
using Materials.Domain.Codes;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

internal static class ReaderTags
{
    public static async Task<Dictionary<Guid, IReadOnlyList<ReadingTagDto>>> ForContentVersionsAsync(
        MaterialsDbContext db, IReadOnlyList<Guid> versionIds, LanguageCode language, CancellationToken ct)
    {
        var ids = versionIds.Select(ContentVersionId.From).ToList();
        var rows = await (
                from v in db.ContentVersions.AsNoTracking()
                where ids.Contains(v.Id)
                from t in v.Tags
                join tag in db.Tags.Where(x => x.Language == language) on t.Code equals (string)(object)tag.Code
                select new { VersionId = v.Id.Value, Code = tag.Code.Value, tag.Name })
            .ToListAsync(ct);
        return Group(rows.Select(r => (r.VersionId, new ReadingTagDto(r.Code, r.Name))));
    }

    public static async Task<Dictionary<Guid, IReadOnlyList<ReadingTagDto>>> ForCourseVersionsAsync(
        MaterialsDbContext db, IReadOnlyList<Guid> versionIds, LanguageCode language, CancellationToken ct)
    {
        var ids = versionIds.Select(CourseVersionId.From).ToList();
        var rows = await (
                from v in db.CourseVersions.AsNoTracking()
                where ids.Contains(v.Id)
                from t in v.Tags
                join tag in db.Tags.Where(x => x.Language == language) on t.Code equals (string)(object)tag.Code
                select new { VersionId = v.Id.Value, Code = tag.Code.Value, tag.Name })
            .ToListAsync(ct);
        return Group(rows.Select(r => (r.VersionId, new ReadingTagDto(r.Code, r.Name))));
    }

    private static Dictionary<Guid, IReadOnlyList<ReadingTagDto>> Group(IEnumerable<(Guid VersionId, ReadingTagDto Tag)> rows)
        => rows.GroupBy(r => r.VersionId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<ReadingTagDto>)[.. g.Select(r => r.Tag).OrderBy(t => t.Code, StringComparer.Ordinal)]);
}
