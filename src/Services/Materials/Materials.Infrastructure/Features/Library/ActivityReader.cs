using Materials.Application.Features.Library.MyLibrary;
using Materials.Domain.Codes;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Progress;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Library;

internal sealed class ActivityReader(MaterialsDbContext db)
{
    public async Task<IReadOnlyList<ActivityEntry>> FavoritesAsync(string userId, ActivityKey? after, int take, CancellationToken ct)
    {
        var user = UserId.From(userId);
        var rows = db.Favorites.AsNoTracking().Where(f => f.UserId == user);
        if (after is { At: var at, ContentId: var id })
            rows = rows.Where(f => f.AddedAt < at || (f.AddedAt == at && f.ContentId.CompareTo(id) < 0));
        return await rows.OrderByDescending(f => f.AddedAt).ThenByDescending(f => f.ContentId)
            .Take(take).Select(f => new ActivityEntry(f.ContentId, f.AddedAt)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ActivityEntry>> HistoryAsync(
        string userId, UserContentStatus? status, ActivityKey? after, int take, CancellationToken ct)
    {
        var user = UserId.From(userId);
        var rows = db.ContentProgresses.AsNoTracking().Where(s => s.UserId == user);
        if (status is { } wanted)
            rows = rows.Where(s => s.Status == wanted);
        if (after is { At: var at, ContentId: var id })
            rows = rows.Where(s => s.LastActivityAt < at || (s.LastActivityAt == at && s.ContentId.CompareTo(id) < 0));
        return await rows.OrderByDescending(s => s.LastActivityAt).ThenByDescending(s => s.ContentId)
            .Take(take).Select(s => new ActivityEntry(s.ContentId, s.LastActivityAt)).ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, ContentStateDto>> StatesAsync(
        string userId, IReadOnlyCollection<Guid> contentIds, LanguageCode language, CancellationToken ct)
    {
        if (contentIds.Count == 0)
            return new Dictionary<Guid, ContentStateDto>();

        var user = UserId.From(userId);
        var ids = contentIds.Distinct().ToList();
        var states = await db.ContentProgresses.AsNoTracking()
            .Where(s => s.UserId == user && ids.Contains(s.ContentId))
            .Select(s => new { s.ContentId, s.Status, s.ProgressPercent, s.TimeSpentSec, s.CompletedAt })
            .ToDictionaryAsync(s => s.ContentId, ct);
        var positions = await db.ReadingPositions.AsNoTracking()
            .Where(p => p.UserId == user && p.Language == language && ids.Contains(p.ContentId))
            .ToDictionaryAsync(p => p.ContentId, p => p.Position, ct);
        var favorites = (await db.Favorites.AsNoTracking()
            .Where(f => f.UserId == user && ids.Contains(f.ContentId)).Select(f => f.ContentId).ToListAsync(ct)).ToHashSet();
        var ratings = await db.ContentRatings.AsNoTracking()
            .Where(r => r.UserId == user && ids.Contains(r.ContentId))
            .ToDictionaryAsync(r => r.ContentId, r => r.Rating, ct);
        var checklists = (await db.ChecklistStates.AsNoTracking()
                .Where(b => b.UserId == user && b.Done && ids.Contains(b.ContentId))
                .OrderBy(b => b.BlockId).ThenBy(b => b.ItemId)
                .Select(b => new { b.ContentId, b.BlockId, b.ItemId }).ToListAsync(ct))
            .ToLookup(b => b.ContentId, b => new ChecklistItemDone(b.BlockId, b.ItemId));
        return ids.ToDictionary(id => id, id =>
        {
            var state = states.GetValueOrDefault(id);
            return new ContentStateDto(
                state is null ? null : StatusText(state.Status), state?.ProgressPercent ?? 0, positions.GetValueOrDefault(id),
                state?.TimeSpentSec ?? 0, state?.CompletedAt, favorites.Contains(id), ratings.TryGetValue(id, out var r) ? r : null,
                [.. checklists[id]]);
        });
    }

    public async Task<IReadOnlyList<EnrollmentEntry>> EnrollmentsAsync(string userId, Guid? courseId, CancellationToken ct)
    {
        var user = UserId.From(userId);
        var rows = db.Enrollments.AsNoTracking().Where(e => e.UserId == user);
        if (courseId is { } id)
            rows = rows.Where(e => e.CourseId == id);
        return await rows.OrderByDescending(e => e.EnrolledAt).ThenBy(e => e.CourseId)
            .Select(e => new EnrollmentEntry(e.CourseId, e.CourseVersionId, e.LastLessonId, e.EnrolledAt, e.CompletedAt))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlySet<Guid>> CompletedAsync(string userId, IReadOnlyCollection<Guid> contentIds, CancellationToken ct)
    {
        if (contentIds.Count == 0)
            return new HashSet<Guid>();

        var user = UserId.From(userId);
        var ids = contentIds.Distinct().ToList();
        return (await db.ContentProgresses.AsNoTracking()
            .Where(s => s.UserId == user && s.Status == UserContentStatus.Completed && ids.Contains(s.ContentId))
            .Select(s => s.ContentId).ToListAsync(ct)).ToHashSet();
    }

    private static string StatusText(UserContentStatus status) => status == UserContentStatus.Completed ? "completed" : "started";
}
