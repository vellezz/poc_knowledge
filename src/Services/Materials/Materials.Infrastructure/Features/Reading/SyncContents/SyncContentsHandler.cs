using System.Globalization;
using Materials.Application.Common;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.SyncContents;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading.SyncContents;

internal sealed class SyncContentsHandler(MaterialsDbContext db, ReaderDictionary dictionary, ContentSummaryReader summaries)
    : IRequestHandler<SyncContentsQuery, Result<SyncResult>>
{
    public const int MaxChanged = 500;

    private const string SincePrefix = "rv|";
    private const string PagePrefix = "rvpage|";
    private const int HexLength = 2 * sizeof(long);

    private sealed record SyncToken(long? Since, long? Upper, long? LastRowVersion, Guid LastVersionId);

    public async Task<Result<SyncResult>> Handle(SyncContentsQuery query, CancellationToken ct)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, ct)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        var token = new SyncToken(null, null, null, Guid.Empty);
        if (query.Since is not null && !TryRead(query.Since, out token))
            return Failure.BadRequest(CatalogErrors.InvalidCursor, "Token synchronizacji jest nieczytelny.");
        var since = token.Since ?? 0;
        var upper = token.Upper ?? await MinActiveRowVersionAsync(ct);
        var visible = db.VisibleContentVersions(reader);

        var window = visible.Where(v => v.RowVersion >= since && v.RowVersion < upper);
        if (token.LastRowVersion is { } last)
        {
            var lastId = ContentVersionId.From(token.LastVersionId);
            window = window.Where(v => v.RowVersion > last || (v.RowVersion == last && v.Id.CompareTo(lastId) > 0));
        }

        var page = await window
            .OrderBy(v => v.RowVersion).ThenBy(v => v.Id)
            .Take(MaxChanged + 1)
            .Select(v => new { v.Id, v.RowVersion })
            .ToListAsync(ct);
        var shown = page.Take(MaxChanged).ToList();
        var wanted = shown.Select(v => v.Id).ToList();
        var rows = wanted.Count == 0
            ? []
            : await visible.Where(v => wanted.Contains(v.Id)).Join(db.Contents, v => v.ContentId, c => c.Id, SummaryProjection.Projection).ToListAsync(ct);
        var byVersion = rows.ToDictionary(r => r.VersionId);
        var changed = await summaries.SummariesAsync(
            [.. shown.Where(v => byVersion.ContainsKey(v.Id.Value)).Select(v => byVersion[v.Id.Value])], reader.Language, ct);

        IReadOnlyList<Guid> removed = token is { Since: not null, LastRowVersion: null }
            ? await RemovedAsync(reader, since, upper, ct)
            : [];

        var next = page.Count > MaxChanged
            ? Write(token with { Upper = upper, LastRowVersion = shown[^1].RowVersion, LastVersionId = shown[^1].Id.Value })
            : Write(new SyncToken(upper, null, null, Guid.Empty));
        return new SyncResult(changed, removed, next);
    }

    private async Task<IReadOnlyList<Guid>> RemovedAsync(ReaderContext reader, long since, long upper, CancellationToken ct)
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

    private Task<long> MinActiveRowVersionAsync(CancellationToken ct)
        => db.Database.SqlQuery<long>($"SELECT CAST(MIN_ACTIVE_ROWVERSION() AS bigint) AS [Value]").SingleAsync(ct);

    private static string Write(SyncToken token)
        => token.LastRowVersion is { } last
            ? Cursor.Encode(PagePrefix + string.Join('|', Hex(token.Since), Hex(token.Upper), Hex(last)), token.LastVersionId)
            : Cursor.Encode(SincePrefix + Hex(token.Since), Guid.Empty);

    private static string Hex(long? value) => value?.ToString("x16", CultureInfo.InvariantCulture) ?? string.Empty;

    private static bool TryRead(string text, out SyncToken token)
    {
        token = new SyncToken(null, null, null, Guid.Empty);
        if (!Cursor.TryDecode(text, out var key, out var id)) return false;

        if (key.StartsWith(SincePrefix, StringComparison.Ordinal))
        {
            if (!TryHex(key[SincePrefix.Length..], out var since)) return false;
            token = new SyncToken(since, null, null, Guid.Empty);
            return true;
        }

        if (!key.StartsWith(PagePrefix, StringComparison.Ordinal)) return false;
        var parts = key[PagePrefix.Length..].Split('|');
        if (parts.Length != 3 || !TryHex(parts[1], out var upper) || !TryHex(parts[2], out var last)) return false;
        long? firstSince = null;
        if (parts[0].Length > 0)
        {
            if (!TryHex(parts[0], out var parsed)) return false;
            firstSince = parsed;
        }

        token = new SyncToken(firstSince, upper, last, id);
        return true;
    }

    private static bool TryHex(string text, out long value)
        => long.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value) && text.Length == HexLength;
}
