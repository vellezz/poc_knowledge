using System.Globalization;
using System.Text.RegularExpressions;
using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.Reading;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Queries.Reading;

internal enum ReaderSort
{
    /// <summary><c>PublishedAt</c> malejąco, remis po <c>Id</c> wersji.</summary>
    Newest,

    /// <summary>Tytuł rosnąco wg kolacji języka ze słownika, remis po <c>Id</c> wersji.</summary>
    Title,
}

/// <summary>Pozycja ostatniego elementu poprzedniej strony (z kursora): klucz sortowania i <c>Id</c> wersji.</summary>
internal sealed record ListPosition(DateTimeOffset PublishedAt, string Title, Guid VersionId);

internal sealed record ReaderPage(ReaderSort Sort, ListPosition? After, int Take);

/// <summary>Kolacja tytułów z kolumną identyfikatora wersji — wynik surowego zapytania z kolacją ze słownika języków.</summary>
internal sealed class TitleKey
{
    public Guid VersionId { get; set; }

    public string SortTitle { get; set; } = string.Empty;
}

/// <summary>
/// Listy czytelnika: parametry (sortowanie, kursor, limit), stronicowanie keyset dla obu porządków i kursor następnej
/// strony. Kursor niesie porządek, klucz sortowania i <c>Id</c> wersji; kursor jednego porządku jest odrzucany w drugim.
/// </summary>
internal static partial class ReaderListing
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;

    private const string NewestPrefix = "newest|";
    private const string TitlePrefix = "title|";
    private const string TimeFormat = "O";

    [GeneratedRegex("^[A-Za-z0-9_]+$")]
    private static partial Regex CollationPattern();

    public static Result<ReaderPage> Parse(string? sort, string? cursor, int? limit)
    {
        var take = limit ?? DefaultLimit;
        if (take is < 1 or > MaxLimit)
        {
            return Failure.BadRequest(CatalogErrors.InvalidParameter, $"Parametr limit musi być od 1 do {MaxLimit}.");
        }

        ReaderSort order;
        switch (sort)
        {
            case null or "newest":
                order = ReaderSort.Newest;
                break;
            case "title":
                order = ReaderSort.Title;
                break;
            default:
                return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr sort to newest albo title.");
        }

        if (cursor is null)
        {
            return new ReaderPage(order, null, take);
        }

        return TryReadPosition(cursor, order, out var after)
            ? new ReaderPage(order, after, take)
            : Failure.BadRequest(CatalogErrors.InvalidCursor, "Kursor jest nieczytelny albo pochodzi z innego sortowania.");
    }

    private static bool TryReadPosition(string cursor, ReaderSort sort, out ListPosition? position)
    {
        position = null;
        if (!Cursor.TryDecode(cursor, out var key, out var id))
        {
            return false;
        }

        if (sort == ReaderSort.Newest && key.StartsWith(NewestPrefix, StringComparison.Ordinal)
            && DateTimeOffset.TryParseExact(key[NewestPrefix.Length..], TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at))
        {
            position = new ListPosition(at, string.Empty, id);
            return true;
        }

        if (sort == ReaderSort.Title && key.StartsWith(TitlePrefix, StringComparison.Ordinal))
        {
            position = new ListPosition(default, key[TitlePrefix.Length..], id);
            return true;
        }

        return false;
    }

    /// <summary>Kursor następnej strony po elemencie (<paramref name="publishedAt"/>, <paramref name="title"/>, <paramref name="versionId"/>).</summary>
    public static string CursorAfter(ReaderSort sort, DateTimeOffset publishedAt, string title, Guid versionId)
        => sort == ReaderSort.Newest
            ? Cursor.Encode(NewestPrefix + publishedAt.ToString(TimeFormat, CultureInfo.InvariantCulture), versionId)
            : Cursor.Encode(TitlePrefix + title, versionId);

    /// <summary>
    /// Wersje po pozycji kursora, w porządku listy. Dla sortowania po tytule <paramref name="titleKeys"/> niesie tytuł
    /// z kolacją języka: ta sama kolumna służy porównaniu keyset i <c>ORDER BY</c>, więc oba używają tej samej kolacji.
    /// </summary>
    public static IQueryable<TVersion> Ordered<TVersion>(IQueryable<TVersion> versions, ReaderPage page, IQueryable<TitleKey>? titleKeys)
        where TVersion : class, IWorkflowVersion
    {
        var after = page.After;
        if (page.Sort == ReaderSort.Newest)
        {
            if (after is not null)
            {
                var at = after.PublishedAt;
                var id = after.VersionId;
                versions = versions.Where(v => v.PublishedAt < at || (v.PublishedAt == at && v.Id.CompareTo(id) > 0));
            }

            return versions.OrderByDescending(v => v.PublishedAt).ThenBy(v => v.Id);
        }

        var keyed = versions.Join(titleKeys ?? throw new ArgumentNullException(nameof(titleKeys)),
            v => v.Id, k => k.VersionId, (v, k) => new { Version = v, k.SortTitle });
        if (after is not null)
        {
            var title = after.Title;
            var id = after.VersionId;
            keyed = keyed.Where(x => string.Compare(x.SortTitle, title) > 0 || (x.SortTitle == title && x.Version.Id.CompareTo(id) > 0));
        }

        return keyed.OrderBy(x => x.SortTitle).ThenBy(x => x.Version.Id).Select(x => x.Version);
    }

    /// <summary>
    /// Tytuły wersji z kolacją języka. <c>EF.Functions.Collate</c> wymaga stałej, więc to surowe zapytanie, w którym
    /// nazwa kolacji (ze słownika, sprawdzona wzorcem <c>^[A-Za-z0-9_]+$</c>) jest jedynym wstawionym tekstem;
    /// zapytanie nie ma żadnych wartości, a filtry i keyset dokłada LINQ jako parametry.
    /// </summary>
    public static IQueryable<TitleKey> TitleKeys(CatalogDbContext db, TitleSource source, string collation)
    {
        if (!CollationPattern().IsMatch(collation))
        {
            throw new InvalidOperationException($"Kolacja '{collation}' ze słownika języków ma niedozwolone znaki.");
        }

        var sql = source == TitleSource.ContentVersions
            ? "SELECT [covex_id] AS [VersionId], [covex_title] COLLATE " + collation + " AS [SortTitle] FROM [catalog].[covex_content_version]"
            : "SELECT [cuvex_id] AS [VersionId], [cuvex_title] COLLATE " + collation + " AS [SortTitle] FROM [catalog].[cuvex_course_version]";
        return db.Database.SqlQueryRaw<TitleKey>(sql);
    }
}

internal enum TitleSource
{
    ContentVersions,
    CourseVersions,
}

/// <summary>Język żądania: musi istnieć w słowniku (bez języka zastępczego); daje kolację do sortowania.</summary>
internal static class ReaderLanguages
{
    public static async Task<Result<Language>> FindAsync(CatalogDbContext db, string code, CancellationToken ct)
    {
        var language = await db.Languages.AsNoTracking().SingleOrDefaultAsync(l => l.Code == code, ct);
        return language is null
            ? Failure.BadRequest(CatalogErrors.InvalidLanguage, $"Język '{code}' nie istnieje w słowniku języków.")
            : language;
    }
}
