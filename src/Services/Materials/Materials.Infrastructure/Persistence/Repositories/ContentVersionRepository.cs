using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Repositories;

internal sealed class ContentVersionRepository(MaterialsDbContext db)
    : EditorialVersionRepository<ContentVersion, ContentVersionId, ContentId>(db), IContentVersionRepository
{
    public async Task<IReadOnlySet<ContentId>> PublishedInAsync(IReadOnlyCollection<ContentId> contentIds, LanguageCode language, CancellationToken ct)
        => (await Versions.AsNoTracking()
            .Where(v => contentIds.Contains(v.ContentId) && v.Language == language && v.State == VersionState.Published)
            .Select(v => v.ContentId).Distinct().ToListAsync(ct)).ToHashSet();

    protected override ContentId SubjectOf(ContentVersion version) => version.ContentId;

    protected override IQueryable<ContentVersion> Of(ContentId subjectId) => Versions.Where(v => v.ContentId == subjectId);

    protected override IQueryable<ContentVersion> WithCollections(IQueryable<ContentVersion> versions)
        => versions
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.People).Include(v => v.Sources)
            .Include(v => v.FollowUps).Include(v => v.References).Include(v => v.Media).Include(v => v.ChecklistItems)
            .AsSplitQuery();
}
