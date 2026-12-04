using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.SyncContents;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;
using Materials.Domain.Workflow;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading.SyncContents;

internal sealed class SyncContentsHandler(
    MaterialsDbContext db, ReaderDictionary dictionary, ContentSummaryReader contents, CourseSummaryReader courses)
    : IRequestHandler<SyncContentsQuery, Result<SyncResult>>
{
    public const int MaxChanged = 500;

    private sealed record SyncToken(long? Since, long? Upper, long? LastRowVersion);

    private sealed record Change(Guid VersionId, long RowVersion, bool IsCourse);

    public async Task<Result<SyncResult>> Handle(SyncContentsQuery query, CancellationToken ct)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, ct)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        var token = new SyncToken(null, null, null);
        if (query.Since is not null && !Cursor.TryDecode(query.Since, out token)) return PagingErrors.InvalidCursor;
        var since = token.Since ?? 0;
        var upper = token.Upper ?? await MinActiveRowVersionAsync(ct);

        // A row version is unique in the whole database, so it puts the changes of contents and courses in one sequence.
        var contentChanges = await ChangedAsync<ContentVersion, ContentVersionId>(db.VisibleContentVersions(reader), since, upper, token.LastRowVersion, ct);
        var courseChanges = await ChangedAsync<CourseVersion, CourseVersionId>(db.VisibleCourseVersions(reader), since, upper, token.LastRowVersion, ct);
        var page = contentChanges.Select(c => new Change(c.VersionId, c.RowVersion, IsCourse: false))
            .Concat(courseChanges.Select(c => new Change(c.VersionId, c.RowVersion, IsCourse: true)))
            .OrderBy(c => c.RowVersion).Take(MaxChanged + 1).ToList();
        var shown = page.Take(MaxChanged).ToList();
        var changed = await ContentsAsync(reader, [.. shown.Where(c => !c.IsCourse).Select(c => c.VersionId)], ct);
        var changedCourses = await CoursesAsync(reader, [.. shown.Where(c => c.IsCourse).Select(c => c.VersionId)], ct);

        var isFirstPage = token is { Since: not null, LastRowVersion: null };
        IReadOnlyList<Guid> removed = isFirstPage ? await RemovedContentsAsync(reader, since, upper, ct) : [];
        IReadOnlyList<Guid> removedCourses = isFirstPage ? await RemovedCoursesAsync(reader, since, upper, ct) : [];

        var next = page.Count > MaxChanged
            ? Cursor.Encode(token with { Upper = upper, LastRowVersion = shown[^1].RowVersion })
            : Cursor.Encode(new SyncToken(upper, null, null));
        return new SyncResult(changed, removed, changedCourses, removedCourses, next);
    }

    private static async Task<List<(Guid VersionId, long RowVersion)>> ChangedAsync<TVersion, TId>(
        IQueryable<TVersion> visible, long since, long upper, long? lastRowVersion, CancellationToken ct)
        where TVersion : EditorialVersion<TId>
        where TId : struct, IEquatable<TId>, IStronglyTypedId<TId>
    {
        var window = visible.Where(v => v.RowVersion >= since && v.RowVersion < upper);
        if (lastRowVersion is { } last) window = window.Where(v => v.RowVersion > last);
        var rows = await window.OrderBy(v => v.RowVersion).Take(MaxChanged + 1).Select(v => new { v.Id, v.RowVersion }).ToListAsync(ct);
        return [.. rows.Select(r => (r.Id.Value, r.RowVersion))];
    }

    private async Task<IReadOnlyList<ContentSummary>> ContentsAsync(ReaderContext reader, IReadOnlyList<Guid> versionIds, CancellationToken ct)
    {
        if (versionIds.Count == 0) return [];
        var wanted = versionIds.Select(ContentVersionId.From).ToList();
        var rows = await db.VisibleContentVersions(reader).Where(v => wanted.Contains(v.Id))
            .Join(db.Contents, v => v.ContentId, c => c.Id, SummaryProjection.Projection).ToListAsync(ct);
        var byVersion = rows.ToDictionary(r => r.VersionId);
        return await contents.SummariesAsync([.. versionIds.Where(byVersion.ContainsKey).Select(id => byVersion[id])], reader.Language, ct);
    }

    private async Task<IReadOnlyList<CourseSummary>> CoursesAsync(ReaderContext reader, IReadOnlyList<Guid> versionIds, CancellationToken ct)
    {
        if (versionIds.Count == 0) return [];
        var wanted = versionIds.Select(CourseVersionId.From).ToList();
        var rows = await db.VisibleCourseVersions(reader).Where(v => wanted.Contains(v.Id))
            .Join(db.Courses, v => v.CourseId, c => c.Id, CourseSummaryProjection.Projection).ToListAsync(ct);
        var byVersion = rows.ToDictionary(r => r.VersionId);
        return await courses.SummariesAsync(reader, [.. versionIds.Where(byVersion.ContainsKey).Select(id => byVersion[id])], ct);
    }

    private async Task<IReadOnlyList<Guid>> RemovedContentsAsync(ReaderContext reader, long since, long upper, CancellationToken ct)
    {
        var visibleNow = db.VisibleContentIds(reader);
        // Query filters are off for this whole query (see OnceVisibleContentVersions), so a deleted material is named here.
        var ids = await db.OnceVisibleContentVersions(reader)
            .Where(v => v.RowVersion >= since && v.RowVersion < upper)
            .Select(v => v.ContentId)
            .Distinct()
            .Where(id => !visibleNow.Contains(id) || db.Contents.Any(c => c.Id == id && c.IsDeleted))
            .ToListAsync(ct);
        return [.. ids.Select(id => id.Value).Order()];
    }

    private async Task<IReadOnlyList<Guid>> RemovedCoursesAsync(ReaderContext reader, long since, long upper, CancellationToken ct)
    {
        var visibleNow = db.VisibleCourseIds(reader);
        var ids = await db.OnceVisibleCourseVersions(reader)
            .Where(v => v.RowVersion >= since && v.RowVersion < upper)
            .Select(v => v.CourseId)
            .Distinct()
            .Where(id => !visibleNow.Contains(id) || db.Courses.Any(c => c.Id == id && c.IsDeleted))
            .ToListAsync(ct);
        return [.. ids.Select(id => id.Value).Order()];
    }

    private Task<long> MinActiveRowVersionAsync(CancellationToken ct)
        => db.Database.SqlQuery<long>($"SELECT CAST(MIN_ACTIVE_ROWVERSION() AS bigint) AS [Value]").SingleAsync(ct);
}
