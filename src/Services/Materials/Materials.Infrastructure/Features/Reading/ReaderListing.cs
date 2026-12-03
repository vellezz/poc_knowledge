using System.Globalization;
using System.Text.RegularExpressions;
using Materials.Application.Common;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Workflow;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

internal enum ReaderSort
{
    Newest,

    Title,
}

internal sealed record ListPosition(DateTimeOffset PublishedAt, string Title, Guid VersionId);

internal sealed record ReaderPage(ReaderSort Sort, ListPosition? After, int Take);

internal sealed class TitleKey
{
    public Guid VersionId { get; set; }

    public string SortTitle { get; set; } = string.Empty;
}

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

    public static string CursorAfter(ReaderSort sort, DateTimeOffset publishedAt, string title, Guid versionId)
        => sort == ReaderSort.Newest
            ? Cursor.Encode(NewestPrefix + publishedAt.ToString(TimeFormat, CultureInfo.InvariantCulture), versionId)
            : Cursor.Encode(TitlePrefix + title, versionId);

    public static IQueryable<TVersion> Ordered<TVersion, TId>(IQueryable<TVersion> versions, ReaderPage page, IQueryable<TitleKey>? titleKeys)
        where TVersion : EditorialVersion<TId>
        where TId : struct, IEquatable<TId>, IComparable<TId>, IStronglyTypedId<TId>
    {
        var after = page.After;
        if (page.Sort == ReaderSort.Newest)
        {
            if (after is not null)
            {
                var at = after.PublishedAt;
                var id = TId.From(after.VersionId);
                versions = versions.Where(v => v.PublishedAt < at || (v.PublishedAt == at && v.Id.CompareTo(id) > 0));
            }

            return versions.OrderByDescending(v => v.PublishedAt).ThenBy(v => v.Id);
        }

        var keyed = versions.Join(titleKeys ?? throw new ArgumentNullException(nameof(titleKeys)),
            v => (Guid)(object)v.Id, k => k.VersionId, (v, k) => new { Version = v, k.SortTitle });
        if (after is not null)
        {
            var title = after.Title;
            var id = TId.From(after.VersionId);
            keyed = keyed.Where(x => string.Compare(x.SortTitle, title) > 0 || (x.SortTitle == title && x.Version.Id.CompareTo(id) > 0));
        }

        return keyed.OrderBy(x => x.SortTitle).ThenBy(x => x.Version.Id).Select(x => x.Version);
    }

    public static IQueryable<TitleKey> TitleKeys(MaterialsDbContext db, TitleSource source, string collation)
    {
        if (!CollationPattern().IsMatch(collation))
        {
            throw new InvalidOperationException($"Kolacja '{collation}' ze słownika języków ma niedozwolone znaki.");
        }

        var sql = source == TitleSource.ContentVersions
            ? "SELECT [covex_id] AS [VersionId], [covex_title] COLLATE " + collation + " AS [SortTitle] FROM [materials].[covex_content_version]"
            : "SELECT [cuvex_id] AS [VersionId], [cuvex_title] COLLATE " + collation + " AS [SortTitle] FROM [materials].[cuvex_course_version]";
        return db.Database.SqlQueryRaw<TitleKey>(sql);
    }
}

internal enum TitleSource
{
    ContentVersions,
    CourseVersions,
}
