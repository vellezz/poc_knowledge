using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Workflow;
using Materials.Infrastructure.Features.Common;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Repositories;

internal abstract class EditorialVersionRepository<TVersion, TId, TSubjectId>(MaterialsDbContext db)
    where TVersion : EditorialVersion<TId>
    where TId : struct, IEquatable<TId>, IStronglyTypedId<TId>
{
    protected DbSet<TVersion> Versions => db.Set<TVersion>();

    public Task<TVersion?> GetAsync(TId id, CancellationToken ct) => WithCollections(Versions).SingleOrDefaultAsync(v => v.Id.Equals(id), ct);

    public async Task<TVersion?> GetForRevisionAsync(TId id, CancellationToken ct)
    {
        var version = await GetAsync(id, ct);
        if (version is null) return null;

        // The row is written even when only its child rows change, so every revision gets a new row version and conflicts with a concurrent one.
        db.Entry(version).State = EntityState.Modified;
        return version;
    }

    public Task<TVersion?> FindPublishedAsync(TSubjectId subjectId, LanguageCode language, CancellationToken ct)
        => WithCollections(Of(subjectId)).SingleOrDefaultAsync(v => v.Language == language && v.State == VersionState.Published, ct);

    public async Task<IReadOnlyList<TVersion>> ListPublishedAsync(TSubjectId subjectId, CancellationToken ct)
        => await Of(subjectId).Where(v => v.State == VersionState.Published).ToListAsync(ct);

    public async Task<VersionLine> GetLineAsync(TSubjectId subjectId, LanguageCode language, CancellationToken ct)
    {
        var openStates = EditorialVersion<TId>.OpenStates;
        var line = await Of(subjectId).AsNoTracking().Where(v => v.Language == language)
            .Select(v => new { v.VersionNo, IsOpen = openStates.Contains(v.State) }).ToListAsync(ct);
        return new VersionLine(line.Count == 0 ? null : VersionNo.FromStored(line.Max(v => v.VersionNo.Value)), line.Any(v => v.IsOpen));
    }

    public Task<bool> IsStaleAsync(TVersion version, CancellationToken ct)
        => StaleCheck.IsStaleAsync<TVersion, TId>(Of(SubjectOf(version)), version.SourceVersionId?.Value, ct);

    public Task<bool> IsSourceOfAnotherAsync(TId id, CancellationToken ct)
        => Versions.AnyAsync(v => v.SourceVersionId != null && v.SourceVersionId.Value.Equals(id), ct);

    public async Task<TId?> FindCurrentSourceAsync(TVersion version, CancellationToken ct)
    {
        if (version.SourceVersionId is not { } sourceId) return null;
        var line = await Of(SubjectOf(version)).AsNoTracking().Select(v => new { v.Id, v.Language, v.VersionNo, v.State }).ToListAsync(ct);
        var language = line.Single(v => v.Id.Equals(sourceId)).Language;
        return line.Where(v => v.Language == language && (v.State is VersionState.Published or VersionState.Withdrawn)).MaxBy(v => v.VersionNo)?.Id;
    }

    public async Task<IReadOnlyList<TVersion>> ListDueForPublicationAsync(DateTimeOffset now, int atMost, CancellationToken ct)
        => await WithCollections(Versions).Where(v => v.State == VersionState.Approved && v.PublishAt != null && v.PublishAt <= now)
            .OrderBy(v => v.PublishAt).Take(atMost).ToListAsync(ct);

    public void Add(TVersion version) => Versions.Add(version);

    public void Remove(TVersion version) => Versions.Remove(version);

    protected abstract TSubjectId SubjectOf(TVersion version);

    protected abstract IQueryable<TVersion> Of(TSubjectId subjectId);

    protected abstract IQueryable<TVersion> WithCollections(IQueryable<TVersion> versions);
}
