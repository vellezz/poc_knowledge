using Materials.Domain.Common;
using Materials.Domain.Contents;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class ContentRepository(MaterialsWriteDbContext db) : IContentRepository
{
    public Task<Content?> GetAsync(ContentId id, CancellationToken ct)
        => db.Contents.SingleOrDefaultAsync(c => c.Id == id && !c.IsDeleted, ct);

    public Task<bool> SlugExistsAsync(Slug slug, CancellationToken ct) => db.Contents.AnyAsync(c => c.Slug == slug, ct);

    public void Add(Content content) => db.Contents.Add(content);

    public async Task<ContentUsage> FindUsageAsync(ContentId id, CancellationToken ct)
    {
        var quizIds = await db.ContentVersions.AsNoTracking()
            .Where(v => v.ContentId == id && v.State != ContentUsage.IgnoredVersionState)
            .SelectMany(v => v.References)
            .Where(r => r.Kind == ContentUsage.CheckingKind && r.Role == ContentUsage.CheckingRole && r.ExternalId != null)
            .Select(r => r.ExternalId!.Value).Distinct().ToListAsync(ct);
        if (quizIds.Count > 0)
        {
            return new ContentUsage(quizIds, []);
        }

        var liveStates = ContentUsage.LiveCourseStates;
        var courseIds = await db.CourseVersions.AsNoTracking()
            .Where(v => liveStates.Contains(v.State) && db.Courses.Any(c => c.Id == v.CourseId && !c.IsDeleted))
            .SelectMany(v => v.Modules.SelectMany(m => m.Lessons).Where(l => l.ContentId == id).Select(_ => v.CourseId))
            .Distinct().ToListAsync(ct);
        return new ContentUsage([], [.. courseIds.Select(c => c.Value)]);
    }
}
