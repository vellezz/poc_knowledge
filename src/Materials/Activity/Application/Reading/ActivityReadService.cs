using System.Text.Json.Serialization;
using Materials.Activity.Domain.Model;
using Materials.Activity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Application.Reading;

/// <summary>Pozycja keyset list „moje”: czas sortowania (malejąco) i materiał (remisy).</summary>
public sealed record ActivityKey(DateTimeOffset At, Guid ContentId);

/// <summary>Wiersz listy z Aktywności: materiał i jego czas sortowania (dodanie do ulubionych albo ostatnia aktywność).</summary>
public sealed record ActivityEntry(Guid ContentId, DateTimeOffset At)
{
    public ActivityKey Key => new(At, ContentId);
}

/// <summary>
/// Stan materiału użytkownika dla języka żądania. <see cref="Status"/> to <c>started|completed</c> albo <c>null</c>
/// (materiał nigdy nie otwarty — zawsze w odpowiedzi, także jako <c>null</c>); <see cref="Position"/> to pozycja
/// w języku żądania (D9), 0 gdy jej nie ma; <see cref="ChecklistDone"/> — tylko odhaczone pozycje.
/// </summary>
public sealed record ContentStateDto(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Status,
    int ProgressPercent, int Position, long TimeSpentSec, DateTimeOffset? CompletedAt, bool IsFavorite, int? Rating,
    IReadOnlyList<ChecklistItemDone> ChecklistDone);

public sealed record ChecklistItemDone(string BlockId, string ItemId);

/// <summary>Zapis użytkownika na kurs (wiersz Aktywności).</summary>
public sealed record EnrollmentEntry(Guid CourseId, Guid CourseVersionId, Guid? LastLessonId, DateTimeOffset EnrolledAt, DateTimeOffset? CompletedAt);

/// <summary>
/// Odczyty Aktywności dla list „moje”: strony identyfikatorów w porządku keyset (widoczność składa host z Katalogiem)
/// i stany wielu materiałów naraz — po jednym zapytaniu na tabelę, bez zapytań na pozycję.
/// </summary>
public sealed class ActivityReadService(ActivityDbContext db)
{
    /// <summary>Ulubione od najnowszego dodania; po <paramref name="after"/> (wyłącznie).</summary>
    public async Task<IReadOnlyList<ActivityEntry>> FavoritesAsync(string userId, ActivityKey? after, int take, CancellationToken ct)
    {
        var rows = db.Favorites.AsNoTracking().Where(f => f.UserId == userId);
        if (after is { At: var at, ContentId: var id })
            rows = rows.Where(f => f.AddedAt < at || (f.AddedAt == at && f.ContentId.CompareTo(id) < 0));
        return await rows.OrderByDescending(f => f.AddedAt).ThenByDescending(f => f.ContentId)
            .Take(take).Select(f => new ActivityEntry(f.ContentId, f.AddedAt)).ToListAsync(ct);
    }

    /// <summary>Materiały z aktywnością od najnowszej; <paramref name="status"/> zawęża do rozpoczętych albo ukończonych.</summary>
    public async Task<IReadOnlyList<ActivityEntry>> HistoryAsync(
        string userId, UserContentStatus? status, ActivityKey? after, int take, CancellationToken ct)
    {
        var rows = db.UserContentStates.AsNoTracking().Where(s => s.UserId == userId);
        if (status is { } wanted)
            rows = rows.Where(s => s.Status == wanted);
        if (after is { At: var at, ContentId: var id })
            rows = rows.Where(s => s.LastActivityAt < at || (s.LastActivityAt == at && s.ContentId.CompareTo(id) < 0));
        return await rows.OrderByDescending(s => s.LastActivityAt).ThenByDescending(s => s.ContentId)
            .Take(take).Select(s => new ActivityEntry(s.ContentId, s.LastActivityAt)).ToListAsync(ct);
    }

    /// <summary>Stany podanych materiałów dla języka żądania (każdy identyfikator w wyniku, także bez żadnego wiersza).</summary>
    public async Task<IReadOnlyDictionary<Guid, ContentStateDto>> StatesAsync(
        string userId, IReadOnlyCollection<Guid> contentIds, string language, CancellationToken ct)
    {
        if (contentIds.Count == 0)
            return new Dictionary<Guid, ContentStateDto>();

        var ids = contentIds.Distinct().ToList();
        var states = await db.UserContentStates.AsNoTracking()
            .Where(s => s.UserId == userId && ids.Contains(s.ContentId)).ToDictionaryAsync(s => s.ContentId, ct);
        var positions = await db.UserContentPositions.AsNoTracking()
            .Where(p => p.UserId == userId && p.Language == language && ids.Contains(p.ContentId))
            .ToDictionaryAsync(p => p.ContentId, p => p.Position, ct);
        var favorites = (await db.Favorites.AsNoTracking()
            .Where(f => f.UserId == userId && ids.Contains(f.ContentId)).Select(f => f.ContentId).ToListAsync(ct)).ToHashSet();
        var ratings = await db.ContentRatings.AsNoTracking()
            .Where(r => r.UserId == userId && ids.Contains(r.ContentId))
            .ToDictionaryAsync(r => r.ContentId, r => r.Rating, ct);
        var checklists = (await db.BlockStates.AsNoTracking()
                .Where(b => b.UserId == userId && b.Done && ids.Contains(b.ContentId))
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

    /// <summary>Zapisy użytkownika od najnowszego.</summary>
    public async Task<IReadOnlyList<EnrollmentEntry>> EnrollmentsAsync(string userId, Guid? courseId, CancellationToken ct)
    {
        var rows = db.Enrollments.AsNoTracking().Where(e => e.UserId == userId);
        if (courseId is { } id)
            rows = rows.Where(e => e.CourseId == id);
        return await rows.OrderByDescending(e => e.EnrolledAt).ThenBy(e => e.CourseId)
            .Select(e => new EnrollmentEntry(e.CourseId, e.CourseVersionId, e.LastLessonId, e.EnrolledAt, e.CompletedAt))
            .ToListAsync(ct);
    }

    /// <summary>Które z podanych materiałów użytkownik ukończył.</summary>
    public async Task<IReadOnlySet<Guid>> CompletedAsync(string userId, IReadOnlyCollection<Guid> contentIds, CancellationToken ct)
    {
        if (contentIds.Count == 0)
            return new HashSet<Guid>();

        var ids = contentIds.Distinct().ToList();
        return (await db.UserContentStates.AsNoTracking()
            .Where(s => s.UserId == userId && s.Status == UserContentStatus.Completed && ids.Contains(s.ContentId))
            .Select(s => s.ContentId).ToListAsync(ct)).ToHashSet();
    }

    public static string StatusText(UserContentStatus status) => status == UserContentStatus.Completed ? "completed" : "started";
}
