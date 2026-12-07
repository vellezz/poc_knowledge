using Materials.Application.Features.Library.MyLibrary;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Favorites;
using Materials.Domain.Library.Progress;
using Materials.Infrastructure.Features.Reading;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Library;

internal sealed class ActivityReader(MaterialsDbContext db)
{
    public async Task<IReadOnlyList<FavoriteEntry>> FavoritesAsync(UserId userId, ReaderContext reader, ActivityKey? after, int take, CancellationToken ct)
    {
        var visibleContents = db.VisibleContentVersions(reader);
        var visibleCourses = db.VisibleCourseVersions(reader);
        var rows = db.Favorites.AsNoTracking().Where(f => f.UserId == userId
            && ((f.Kind == FavoriteKind.Content && visibleContents.Any(v => (Guid)v.ContentId == f.SubjectId))
                || (f.Kind == FavoriteKind.Course && visibleCourses.Any(v => (Guid)v.CourseId == f.SubjectId))));
        if (after is { At: var at, ContentId: var id })
            rows = rows.Where(f => f.AddedAt < at || (f.AddedAt == at && f.SubjectId.CompareTo(id) < 0));
        return await rows.OrderByDescending(f => f.AddedAt).ThenByDescending(f => f.SubjectId)
            .Take(take).Select(f => new FavoriteEntry(f.Kind, f.SubjectId, f.AddedAt)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ActivityEntry>> HistoryAsync(
        UserId userId, ReaderContext reader, UserContentStatus? status, ActivityKey? after, int take, CancellationToken ct)
    {
        var visible = db.VisibleContentVersions(reader);
        var rows = db.ContentProgresses.AsNoTracking().Where(s => s.UserId == userId && visible.Any(v => (Guid)v.ContentId == s.ContentId));
        if (status is { } wanted)
            rows = rows.Where(s => s.Status == wanted);
        if (after is { At: var at, ContentId: var id })
            rows = rows.Where(s => s.LastActivityAt < at || (s.LastActivityAt == at && s.ContentId.CompareTo(id) < 0));
        return await rows.OrderByDescending(s => s.LastActivityAt).ThenByDescending(s => s.ContentId)
            .Take(take).Select(s => new ActivityEntry(s.ContentId, s.LastActivityAt)).ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, ContentStateDto>> StatesAsync(
        UserId userId, IReadOnlyCollection<Guid> contentIds, LanguageCode language, CancellationToken ct)
    {
        if (contentIds.Count == 0)
            return new Dictionary<Guid, ContentStateDto>();

        var ids = contentIds.Distinct().ToList();
        var states = await db.ContentProgresses.AsNoTracking()
            .Where(s => s.UserId == userId && ids.Contains(s.ContentId))
            .Select(s => new { s.ContentId, s.Status, s.ProgressPercent, s.TimeSpentSec, s.CompletedAt })
            .ToDictionaryAsync(s => s.ContentId, ct);
        var positions = await db.ReadingPositions.AsNoTracking()
            .Where(p => p.UserId == userId && p.Language == language && ids.Contains(p.ContentId))
            .ToDictionaryAsync(p => p.ContentId, p => p.Position, ct);
        var favorites = (await db.Favorites.AsNoTracking()
            .Where(f => f.UserId == userId && f.Kind == FavoriteKind.Content && ids.Contains(f.SubjectId)).Select(f => f.SubjectId).ToListAsync(ct)).ToHashSet();
        var ratings = await db.ContentRatings.AsNoTracking()
            .Where(r => r.UserId == userId && ids.Contains(r.ContentId))
            .ToDictionaryAsync(r => r.ContentId, r => r.Rating, ct);
        var checklists = (await db.ChecklistStates.AsNoTracking()
                .Where(b => b.UserId == userId && b.Done && ids.Contains(b.ContentId))
                .OrderBy(b => b.BlockId).ThenBy(b => b.ItemId)
                .Select(b => new { b.ContentId, b.BlockId, b.ItemId }).ToListAsync(ct))
            .ToLookup(b => b.ContentId, b => new ChecklistItemDone(b.BlockId, b.ItemId));
        return ids.ToDictionary(id => id, id =>
        {
            var state = states.GetValueOrDefault(id);
            return new ContentStateDto(
                state is null ? null : EnumText.ToText(state.Status), state?.ProgressPercent ?? 0, positions.GetValueOrDefault(id),
                state?.TimeSpentSec ?? 0, state?.CompletedAt, favorites.Contains(id), ratings.TryGetValue(id, out var r) ? r : null,
                [.. checklists[id]]);
        });
    }

    public async Task<CourseStateDto> CourseStateAsync(UserId userId, Guid courseId, CancellationToken ct)
    {
        var isFavorite = await db.Favorites.AsNoTracking().AnyAsync(f => f.UserId == userId && f.Kind == FavoriteKind.Course && f.SubjectId == courseId, ct);
        return new CourseStateDto(isFavorite);
    }

    public async Task<IReadOnlyList<EnrollmentEntry>> EnrollmentsAsync(UserId userId, Guid? courseId, CancellationToken ct)
    {
        var rows = db.Enrollments.AsNoTracking().Where(e => e.UserId == userId);
        if (courseId is { } id)
            rows = rows.Where(e => e.CourseId == id);
        return await rows.OrderByDescending(e => e.EnrolledAt).ThenBy(e => e.CourseId)
            .Select(e => new EnrollmentEntry(e.CourseId, e.CourseVersionId, e.LastLessonId, e.EnrolledAt, e.CompletedAt))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlySet<Guid>> CompletedAsync(UserId userId, IReadOnlyCollection<Guid> contentIds, CancellationToken ct)
    {
        if (contentIds.Count == 0)
            return new HashSet<Guid>();

        var ids = contentIds.Distinct().ToList();
        return (await db.ContentProgresses.AsNoTracking()
            .Where(s => s.UserId == userId && s.Status == UserContentStatus.Completed && ids.Contains(s.ContentId))
            .Select(s => s.ContentId).ToListAsync(ct)).ToHashSet();
    }
}
