using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Queries.Versions;

/// <summary>Fakty o wersji potrzebne do wyliczenia nieaktualności tłumaczenia.</summary>
internal sealed record VersionFacts(Guid Id, string Language, int VersionNo, VersionState State, bool IsMajorChange);

/// <summary>Nieaktualność tłumaczeń na stronie odczytu: fakty o wersjach z bazy, reguła z <see cref="TranslationStaleness"/>.</summary>
internal static class StaleCheck
{
    /// <param name="versionsOfContent">Wszystkie wersje materiału (źródło tłumaczenia należy do tego samego materiału).</param>
    public static bool IsStale(Guid? sourceVersionId, IReadOnlyCollection<VersionFacts> versionsOfContent)
        => TranslationStaleness.IsStale(sourceVersionId,
            [.. versionsOfContent.Select(v => new VersionLineFact(v.Id, v.Language, v.VersionNo, v.State, v.IsMajorChange))]);

    public static async Task<List<VersionFacts>> LoadFactsAsync(CatalogDbContext db, Guid contentId, CancellationToken ct)
        => await db.ContentVersions.AsNoTracking()
            .Where(v => v.ContentId == contentId)
            .Select(v => new VersionFacts(v.Id, v.Language, v.VersionNo, v.State, v.IsMajorChange))
            .ToListAsync(ct);

    public static async Task<bool> IsStaleAsync(CatalogDbContext db, Guid contentId, Guid? sourceVersionId, CancellationToken ct)
        => sourceVersionId is not null && IsStale(sourceVersionId, await LoadFactsAsync(db, contentId, ct));

    /// <summary>Fakty o wersjach kursu (ta sama reguła nieaktualności co dla materiałów).</summary>
    public static async Task<List<VersionFacts>> LoadCourseFactsAsync(CatalogDbContext db, Guid courseId, CancellationToken ct)
        => await db.CourseVersions.AsNoTracking()
            .Where(v => v.CourseId == courseId)
            .Select(v => new VersionFacts(v.Id, v.Language, v.VersionNo, v.State, v.IsMajorChange))
            .ToListAsync(ct);

    public static async Task<bool> IsCourseStaleAsync(CatalogDbContext db, Guid courseId, Guid? sourceVersionId, CancellationToken ct)
        => sourceVersionId is not null && IsStale(sourceVersionId, await LoadCourseFactsAsync(db, courseId, ct));
}
