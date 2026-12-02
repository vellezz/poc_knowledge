using System.Data;
using Materials.Application.Common;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.SyncContents;
using Materials.Infrastructure.Persistence.Read;
using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>
/// Synchronizacja różnicowa materiałów (<c>GET /v1/catalog/sync?since</c>) ze znakiem wodnym <c>rowversion</c>.
/// <para>
/// Na początku żądania <c>upper = MIN_ACTIVE_ROWVERSION()</c>: najniższa wartość <c>rowversion</c> trzymana jeszcze
/// przez otwartą transakcję, więc każdy wiersz wersji poniżej niej jest zatwierdzony, a każda transakcja otwarta w tej
/// chwili zapisze wartość ≥ <c>upper</c>. Okno to wiersze <c>ContentVersion</c> z <c>since ≤ RowVersion &lt; upper</c>
/// (bez <c>since</c> — bez dolnej granicy). Żadnego zegara; działa tak samo przy blokującym READ COMMITTED
/// i przy <c>READ_COMMITTED_SNAPSHOT</c>.
/// </para>
/// <para>
/// <c>changed</c>: materiały widoczne teraz, których obecnie opublikowana wersja (w języku żądania) ma
/// <c>RowVersion</c> w oknie, rosnąco po (<c>RowVersion</c>, <c>Id</c> wersji), najwyżej <see cref="MaxChanged"/>.
/// <c>removed</c>: materiały niewidoczne teraz, które mają w oknie wersję, przez którą mogły być widoczne
/// (<see cref="Visibility.OnceVisibleContentVersions"/>: ten język, to experience, kiedyś opublikowana). Każda zmiana, po której
/// materiał przestaje być widoczny, aktualizuje taki wiersz (wycofanie, wyparcie, usunięcie — opublikowane wersje
/// usuwanego materiału przechodzą do <c>withdrawn</c>), więc trafia do okna. Ograniczenie do takich wersji (zamiast
/// „dowolna wersja w języku”) nie gubi usunięć i nie zdradza materiałów innego experience przez zapis ich szkiców.
/// </para>
/// <para>
/// Token to <see cref="Cursor"/>: <c>k = "rv|&lt;upper hex&gt;"</c> (punkt odniesienia) albo, gdy zmian jest więcej
/// niż <see cref="MaxChanged"/>, <c>k = "rvpage|&lt;since hex lub pusty&gt;|&lt;upper hex&gt;|&lt;ostatni RowVersion hex&gt;"</c>
/// z <c>id</c> ostatniej wersji — kontynuacja w tym samym oknie. <c>removed</c> przychodzi w pierwszej części okna;
/// <c>upper</c> jako <c>next</c> pada dopiero po wyczerpaniu okna.
/// </para>
/// </summary>
internal sealed class SyncContentsHandler(MaterialsReadDbContext db, ReaderDictionary dictionary, ContentSummaryReader summaries)
    : IRequestHandler<SyncContents, Result<SyncResult>>
{
    public const int MaxChanged = 500;

    private const string SincePrefix = "rv|";
    private const string PagePrefix = "rvpage|";
    private const int RowVersionLength = 8;

    private static readonly byte[] Lowest = new byte[RowVersionLength];

    private sealed record SyncToken(byte[]? Since, byte[]? Upper, byte[]? LastRowVersion, Guid LastVersionId);

    /// <summary>Wiersz okna: wersja i jej <c>rowversion</c> (wynik zapytania z parametrami binarnymi).</summary>
    internal sealed class SyncWindow
    {
        public Guid VersionId { get; set; }

        public byte[] RowVersion { get; set; } = [];
    }

    public async Task<Result<SyncResult>> Handle(SyncContents query, CancellationToken ct)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, ct)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        var token = new SyncToken(null, null, null, Guid.Empty);
        if (query.Since is not null && !TryRead(query.Since, out token))
            return Failure.BadRequest(CatalogErrors.InvalidCursor, "Token synchronizacji jest nieczytelny.");
        var upper = token.Upper ?? await MinActiveRowVersionAsync(ct);
        var visible = db.VisibleContentVersions(reader);

        // Strona okna: identyfikatory i rowversion w kolejności, potem streszczenia tych wersji (z tagami) w tej kolejności.
        var window = Window(token.Since, upper, token.LastRowVersion, token.LastVersionId);
        var page = await visible
            .Join(window, v => v.Id, w => w.VersionId, (v, w) => w)
            .OrderBy(w => w.RowVersion).ThenBy(w => w.VersionId)
            .Take(MaxChanged + 1)
            .ToListAsync(ct);
        var shown = page.Take(MaxChanged).ToList();
        var shownIds = shown.Select(w => w.VersionId).ToList();
        var rows = shownIds.Count == 0
            ? []
            : await visible.Where(v => shownIds.Contains(v.Id)).Join(db.Contents, v => v.ContentId, c => c.Id, SummaryProjection.Projection).ToListAsync(ct);
        // Wersja wycofana między zapytaniami (już poza oknem) wypada tu i przyjdzie w removed następnej synchronizacji.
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
        var ids = await db.OnceVisibleContentVersions(reader)
            .Where(v => inWindow.Contains(v.Id))
            .Select(v => v.ContentId)
            .Distinct()
            .Where(id => !visibleNow.Contains(id))
            .ToListAsync(ct);
        return [.. ids.Order()];
    }

    /// <summary>
    /// Wiersze wersji z <c>RowVersion</c> w [<paramref name="since"/>, <paramref name="upper"/>) i — przy kontynuacji —
    /// po pozycji (<paramref name="lastRowVersion"/>, <paramref name="lastVersionId"/>). Porównanie wartości
    /// <c>rowversion</c> nie ma odpowiednika w LINQ, więc to stałe zapytanie z parametrami binarnymi.
    /// </summary>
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

    /// <summary>8 bajtów <c>rowversion</c> w hex; pusty tekst to brak wartości (pełna synchronizacja).</summary>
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
