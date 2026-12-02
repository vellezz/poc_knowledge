using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.Courses;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Common;

internal sealed record VersionFacts(Guid Id, LanguageCode Language, int VersionNo, VersionState State, bool IsMajorChange);

internal static class StaleCheck
{
    public static bool IsStale(Guid? sourceVersionId, IReadOnlyCollection<VersionFacts> versionsOfContent)
        => TranslationStaleness.IsStale(sourceVersionId,
            [.. versionsOfContent.Select(v => new VersionLineFact(v.Id, v.Language, v.VersionNo, v.State, v.IsMajorChange))]);

    public static async Task<bool> IsStaleAsync(MaterialsDbContext db, ContentId contentId, Guid? sourceVersionId, CancellationToken ct)
        => sourceVersionId is not null && IsStale(sourceVersionId, await db.ContentVersions.AsNoTracking()
            .Where(v => v.ContentId == contentId)
            .Select(v => new VersionFacts(v.Id.Value, v.Language, v.VersionNo.Value, v.State, v.IsMajorChange))
            .ToListAsync(ct));

    public static async Task<bool> IsCourseStaleAsync(MaterialsDbContext db, CourseId courseId, Guid? sourceVersionId, CancellationToken ct)
        => sourceVersionId is not null && IsStale(sourceVersionId, await db.CourseVersions.AsNoTracking()
            .Where(v => v.CourseId == courseId)
            .Select(v => new VersionFacts(v.Id.Value, v.Language, v.VersionNo.Value, v.State, v.IsMajorChange))
            .ToListAsync(ct));
}
