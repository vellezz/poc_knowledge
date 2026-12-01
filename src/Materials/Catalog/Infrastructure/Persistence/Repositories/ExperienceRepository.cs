using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.CourseVersions;
using Materials.Catalog.Domain.Experiences;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Persistence.Repositories;

internal sealed class ExperienceRepository(CatalogWriteDbContext db) : IExperienceRepository
{
    public Task<Experience?> FindAsync(string code, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(code))
        {
            return Task.FromResult<Experience?>(null);
        }

        var key = DictionaryCode.FromTrusted(code);
        return db.Experiences.SingleOrDefaultAsync(e => e.Code == key, ct);
    }

    public void Add(Experience experience) => db.Experiences.Add(experience);

    public void Remove(Experience experience) => db.Experiences.Remove(experience);

    /// <summary>Wiersze experience wersji materiałów, potem kursów — bez względu na stan i usunięcie rodzica.</summary>
    public async Task<bool> IsUsedByVersionsAsync(Experience experience, CancellationToken ct)
    {
        var code = experience.Code.Value;
        return await db.Set<VersionExperience>().AnyAsync(e => e.Code == code, ct)
               || await db.Set<CourseExperience>().AnyAsync(e => e.Code == code, ct);
    }
}
