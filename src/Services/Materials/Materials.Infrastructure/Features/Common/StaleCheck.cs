using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Common;

internal sealed record VersionFacts(Guid Id, LanguageCode Language, int VersionNo, VersionState State, bool IsMajorChange);

internal static class StaleCheck
{
    public static bool IsStale(Guid? sourceVersionId, IReadOnlyCollection<VersionFacts> versionsOfContent)
        => TranslationStaleness.IsStale(sourceVersionId,
            [.. versionsOfContent.Select(v => new VersionLineFact(v.Id, v.Language, v.VersionNo, v.State, v.IsMajorChange))]);

    public static async Task<List<VersionFacts>> LoadFactsAsync(MaterialsReadDbContext db, Guid contentId, CancellationToken ct)
        => await db.ContentVersions.AsNoTracking()
            .Where(v => v.ContentId == contentId)
            .Select(v => new VersionFacts(v.Id, v.Language, v.VersionNo, v.State, v.IsMajorChange))
            .ToListAsync(ct);

    public static async Task<bool> IsStaleAsync(MaterialsReadDbContext db, Guid contentId, Guid? sourceVersionId, CancellationToken ct)
        => sourceVersionId is not null && IsStale(sourceVersionId, await LoadFactsAsync(db, contentId, ct));

    public static async Task<List<VersionFacts>> LoadCourseFactsAsync(MaterialsReadDbContext db, Guid courseId, CancellationToken ct)
        => await db.CourseVersions.AsNoTracking()
            .Where(v => v.CourseId == courseId)
            .Select(v => new VersionFacts(v.Id, v.Language, v.VersionNo, v.State, v.IsMajorChange))
            .ToListAsync(ct);

    public static async Task<bool> IsCourseStaleAsync(MaterialsReadDbContext db, Guid courseId, Guid? sourceVersionId, CancellationToken ct)
        => sourceVersionId is not null && IsStale(sourceVersionId, await LoadCourseFactsAsync(db, courseId, ct));
}
