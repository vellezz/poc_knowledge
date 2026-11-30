using System.Globalization;
using Materials.Catalog.Common;
using Materials.Catalog.Entities;
using Materials.Shared.Paging;
using Materials.Shared.Results;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Reading;

/// <summary>
/// Synchronizacja różnicowa materiałów (<c>GET /v1/sync?since</c>).
/// <para>
/// Token to kursor (<see cref="Cursor"/>) z czasem serwera bazy (<c>SYSUTCDATETIME()</c>) pobranym na początku żądania
/// — punkt „do”. <c>changed</c>: materiały widoczne teraz, których obecna opublikowana wersja ma <c>PublishedAt</c>
/// w (since, do], rosnąco po (<c>PublishedAt</c>, <c>Id</c> wersji). <c>removed</c>: materiały niewidoczne teraz, którym
/// po <c>since</c> wycofano (jawnie, wyparciem, usunięciem — <c>WorkflowLog.At</c>) wersję, przez którą mogły być
/// widoczne (ten język, to experience), albo które usunięto po <c>since</c> (<c>Content.UpdatedAt</c>).
/// </para>
/// <para>
/// Gdy zmian jest więcej niż <see cref="MaxChanged"/>, <c>next</c> jest tokenem kontynuacji: niesie <c>since</c>,
/// punkt „do” z pierwszej części i pozycję ostatniego elementu; kolejne części mają puste <c>removed</c> (całe
/// <c>removed</c> przychodzi z pierwszą). Ostatnia część zwraca token z punktem „do”, więc to, co zmieniło się
/// w trakcie pobierania części, przyjdzie w następnej synchronizacji.
/// </para>
/// </summary>
public sealed class SyncService(CatalogDbContext db, ContentReadService contents)
{
    public const int MaxChanged = 500;

    private const string SincePrefix = "since|";
    private const string PagePrefix = "page|";
    private const string TimeFormat = "O";

    private sealed record SyncToken(DateTimeOffset? Since, DateTimeOffset? Upto, DateTimeOffset? LastPublishedAt, Guid LastVersionId);

    public async Task<Result<SyncResult>> SyncAsync(ReaderContext reader, string? since, CancellationToken ct)
    {
        var token = new SyncToken(null, null, null, Guid.Empty);
        if (since is not null && !TryRead(since, out token))
        {
            return Failure.BadRequest(CatalogErrors.InvalidCursor, "Token synchronizacji jest nieczytelny.");
        }

        var language = await ReaderLanguages.FindAsync(db, reader.Language, ct);
        if (!language.IsSuccess)
        {
            return language.Failure!;
        }

        var upto = token.Upto ?? await DatabaseClock.UtcNowAsync(db, ct);
        var visible = db.VisibleContentVersions(reader);

        var changed = visible.Where(v => v.PublishedAt <= upto);
        if (token.Since is { } from)
        {
            changed = changed.Where(v => v.PublishedAt > from);
        }

        if (token.LastPublishedAt is { } lastAt)
        {
            var lastId = token.LastVersionId;
            changed = changed.Where(v => v.PublishedAt > lastAt || (v.PublishedAt == lastAt && v.Id.CompareTo(lastId) > 0));
        }

        var rows = await changed.OrderBy(v => v.PublishedAt).ThenBy(v => v.Id)
            .Take(MaxChanged + 1)
            .Select(SummaryRow.Projection)
            .ToListAsync(ct);
        var shown = rows.Take(MaxChanged).ToList();
        var summaries = await contents.SummariesAsync(shown, reader.Language, ct);

        IReadOnlyList<Guid> removed = token is { Since: { } removedSince, LastPublishedAt: null }
            ? await RemovedAsync(reader, removedSince, ct)
            : [];

        var next = rows.Count > MaxChanged
            ? Write(token with { Upto = upto, LastPublishedAt = shown[^1].PublishedAt, LastVersionId = shown[^1].VersionId })
            : Write(new SyncToken(upto, null, null, Guid.Empty));
        return new SyncResult(summaries, removed, next);
    }

    private async Task<IReadOnlyList<Guid>> RemovedAsync(ReaderContext reader, DateTimeOffset since, CancellationToken ct)
    {
        var onceVisible = Visibility.OnceVisible(reader.Experience, reader.Language);

        var withdrawn =
            from log in db.WorkflowLogs.AsNoTracking()
            where log.SubjectKind == SubjectKind.Content && log.ToState == VersionState.Withdrawn && log.At > since
            join version in db.ContentVersions.AsNoTracking().Where(onceVisible) on log.VersionId equals version.Id
            select version.ContentId;

        var deleted = db.Contents.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.IsDeleted && c.UpdatedAt > since)
            .Where(c => db.ContentVersions.Where(onceVisible).Any(v => v.ContentId == c.Id))
            .Select(c => c.Id);

        var visibleNow = db.VisibleContentIds(reader);
        var ids = await withdrawn.Union(deleted).Where(id => !visibleNow.Contains(id)).ToListAsync(ct);
        return [.. ids.Order()];
    }

    private static string Write(SyncToken token)
        => token.LastPublishedAt is { } lastAt
            ? Cursor.Encode(string.Join('|', "page", Time(token.Since), Time(token.Upto), Time(lastAt)), token.LastVersionId)
            : Cursor.Encode(SincePrefix + Time(token.Since), Guid.Empty);

    private static string Time(DateTimeOffset? value) => value?.ToString(TimeFormat, CultureInfo.InvariantCulture) ?? string.Empty;

    private static bool TryRead(string text, out SyncToken token)
    {
        token = new SyncToken(null, null, null, Guid.Empty);
        if (!Cursor.TryDecode(text, out var key, out var id))
        {
            return false;
        }

        if (key.StartsWith(SincePrefix, StringComparison.Ordinal))
        {
            if (!TryTime(key[SincePrefix.Length..], out var since) || since is null)
            {
                return false;
            }

            token = new SyncToken(since, null, null, Guid.Empty);
            return true;
        }

        if (key.StartsWith(PagePrefix, StringComparison.Ordinal))
        {
            var parts = key[PagePrefix.Length..].Split('|');
            if (parts.Length != 3 || !TryTime(parts[0], out var since) || !TryTime(parts[1], out var upto) || upto is null
                || !TryTime(parts[2], out var lastAt) || lastAt is null)
            {
                return false;
            }

            token = new SyncToken(since, upto, lastAt, id);
            return true;
        }

        return false;
    }

    /// <summary>Czas w formacie tokenu; pusty tekst to brak wartości (pełna synchronizacja).</summary>
    private static bool TryTime(string text, out DateTimeOffset? value)
    {
        value = null;
        if (text.Length == 0)
        {
            return true;
        }

        if (!DateTimeOffset.TryParseExact(text, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return false;
        }

        value = parsed;
        return true;
    }
}
