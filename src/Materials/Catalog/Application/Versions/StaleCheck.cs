using Materials.Catalog.Domain.Model;
using Materials.Catalog.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Application.Versions;

/// <summary>Fakty o wersji potrzebne do wyliczenia nieaktualności tłumaczenia.</summary>
internal sealed record VersionFacts(Guid Id, string Language, int VersionNo, VersionState State, bool IsMajorChange);

/// <summary>
/// Nieaktualne tłumaczenie (D7): wersja ma wersję źródłową, a w linii języka źródła tego samego materiału istnieje
/// wersja opublikowana lub później wycofana, oznaczona jako zmiana istotna, o numerze wyższym niż źródło.
/// Liczone przy odczycie, bez kolumny.
/// </summary>
internal static class StaleCheck
{
    /// <param name="versionsOfContent">Wszystkie wersje materiału (źródło tłumaczenia należy do tego samego materiału).</param>
    public static bool IsStale(Guid? sourceVersionId, IReadOnlyCollection<VersionFacts> versionsOfContent)
    {
        if (sourceVersionId is not { } sourceId || versionsOfContent.FirstOrDefault(v => v.Id == sourceId) is not { } source)
        {
            return false;
        }

        return versionsOfContent.Any(v =>
            v.Language == source.Language
            && v.VersionNo > source.VersionNo
            && v.IsMajorChange
            && v.State is VersionState.Published or VersionState.Withdrawn);
    }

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
