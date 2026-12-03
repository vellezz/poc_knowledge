using Materials.Application.Common;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.SyncContents;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace Materials.Infrastructure.Features.Reading.SyncContents;

internal sealed class SyncContentsHandler(MaterialsDbContext db, ReaderDictionary dictionary, ContentSummaryReader summaries)
    : IRequestHandler<SyncContentsQuery, Result<SyncResult>>
{
    public const int MaxChanged = 500;

    private const string SincePrefix = "rv|";
    private const string PagePrefix = "rvpage|";
    private const int RowVersionLength = 8;

    private static readonly byte[] Lowest = new byte[RowVersionLength];

    private sealed record SyncToken(byte[]? Since, byte[]? Upper, byte[]? LastRowVersion, Guid LastVersionId);

    internal sealed class SyncWindow
    {
        public Guid VersionId { get; set; }

        public byte[] RowVersion { get; set; } = [];
    }

    public async Task<Result<SyncResult>> Handle(SyncContentsQuery query, CancellationToken ct)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, ct)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        var token = new SyncToken(null, null, null, Guid.Empty);
        if (query.Since is not null && !TryRead(query.Since, out token))
            return Failure.BadRequest(CatalogErrors.InvalidCursor, "Token synchronizacji jest nieczytelny.");
        var upper = token.Upper ?? await MinActiveRowVersionAsync(ct);
        var visible = db.VisibleContentVersions(reader);

        var window = Window(token.Since, upper, token.LastRowVersion, token.LastVersionId);
        var page = await visible
            .Join(window, v => (Guid)(object)v.Id, w => w.VersionId, (v, w) => w)
            .OrderBy(w => w.RowVersion).ThenBy(w => w.VersionId)
            .Take(MaxChanged + 1)
            .ToListAsync(ct);
        var shown = page.Take(MaxChanged).ToList();
        var shownIds = shown.Select(w => w.VersionId).ToList();
        var wanted = shownIds.Select(ContentVersionId.From).ToList();
        var rows = shownIds.Count == 0
            ? []
            : await visible.Where(v => wanted.Contains(v.Id)).Join(db.Contents, v => v.ContentId, c => c.Id, SummaryProjection.Projection).ToListAsync(ct);
        var byVersion = rows.ToDictionary(r => r.VersionId);
        var changed = await summaries.SummariesAsync([.. shownIds.Where(byVersion.ContainsKey).Select(id => byVersion[id])], reader.Language, ct);

        IReadOnlyList<Guid> removed = token is { Since: not null, LastRowVersion: null }
            ? await RemovedAsync(reader, token.Since, upper, ct)
            : [];

        var next = page.Count > MaxChanged
            ? Write(token with { Upper = upper, LastRowVersion = shown[^1].RowVersion, LastVersionId = shown[^1].VersionId })
            : Write(new SyncToken(upper, null, null, Guid.Empty));
        return new SyncResult(changed, removed, next);
    }

    private async Task<IReadOnlyList<Guid>> RemovedAsync(ReaderContext reader, byte[] since, byte[] upper, CancellationToken ct)
    {
        var inWindow = Window(since, upper, null, Guid.Empty).Select(w => w.VersionId);
        var visibleNow = db.VisibleContentIds(reader);
        // Query filters are off for this whole query (see OnceVisibleContentVersions), so a deleted material is named here.
        var ids = await db.OnceVisibleContentVersions(reader)
            .Where(v => inWindow.Contains((Guid)(object)v.Id))
            .Select(v => v.ContentId)
            .Distinct()
            .Where(id => !visibleNow.Contains(id) || db.Contents.Any(c => c.Id == id && c.IsDeleted))
            .ToListAsync(ct);
        return [.. ids.Select(id => id.Value).Order()];
    }

    private IQueryable<SyncWindow> Window(byte[]? since, byte[] upper, byte[]? lastRowVersion, Guid lastVersionId)
        => db.Database.SqlQueryRaw<SyncWindow>(
            "SELECT [covex_id] AS [VersionId], [covex_row_version] AS [RowVersion] FROM [materials].[covex_content_version] "
            + "WHERE [covex_row_version] >= @since AND [covex_row_version] < @upper "
            + "AND ([covex_row_version] > @lastRowVersion OR ([covex_row_version] = @lastRowVersion AND [covex_id] > @lastVersionId))",
            Binary("@since", since ?? Lowest),
            Binary("@upper", upper),
            Binary("@lastRowVersion", lastRowVersion ?? Lowest),
            new SqlParameter("@lastVersionId", SqlDbType.UniqueIdentifier) { Value = lastVersionId });

    private static SqlParameter Binary(string name, byte[] value)
        => new(name, SqlDbType.Binary, RowVersionLength) { Value = value };

    private async Task<byte[]> MinActiveRowVersionAsync(CancellationToken ct)
        => await db.Database.SqlQueryRaw<byte[]>("SELECT CAST(MIN_ACTIVE_ROWVERSION() AS binary(8)) AS [Value]").SingleAsync(ct);

    private static string Write(SyncToken token)
        => token.LastRowVersion is { } last
            ? Cursor.Encode(PagePrefix + string.Join('|', Hex(token.Since), Hex(token.Upper), Hex(last)), token.LastVersionId)
            : Cursor.Encode(SincePrefix + Hex(token.Since), Guid.Empty);

    private static string Hex(byte[]? value) => value is null ? string.Empty : Convert.ToHexStringLower(value);

    private static bool TryRead(string text, out SyncToken token)
    {
        token = new SyncToken(null, null, null, Guid.Empty);
        if (!Cursor.TryDecode(text, out var key, out var id))
        {
            return false;
        }

        if (key.StartsWith(SincePrefix, StringComparison.Ordinal))
        {
            if (!TryRowVersion(key[SincePrefix.Length..], out var since) || since is null)
            {
                return false;
            }

            token = new SyncToken(since, null, null, Guid.Empty);
            return true;
        }

        if (key.StartsWith(PagePrefix, StringComparison.Ordinal))
        {
            var parts = key[PagePrefix.Length..].Split('|');
            if (parts.Length != 3 || !TryRowVersion(parts[0], out var since)
                || !TryRowVersion(parts[1], out var upper) || upper is null
                || !TryRowVersion(parts[2], out var last) || last is null)
            {
                return false;
            }

            token = new SyncToken(since, upper, last, id);
            return true;
        }

        return false;
    }

    private static bool TryRowVersion(string text, out byte[]? value)
    {
        value = null;
        if (text.Length == 0)
        {
            return true;
        }

        if (text.Length != RowVersionLength * 2)
        {
            return false;
        }

        try
        {
            value = Convert.FromHexString(text);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
