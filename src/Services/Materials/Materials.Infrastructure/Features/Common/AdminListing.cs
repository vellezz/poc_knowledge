using System.Globalization;
using Materials.Application.Common;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Common;

/// <summary>Sparsowane parametry listy panelu (materiały, kursy): limit, filtry i kursor (<c>UpdatedAt</c>, <c>Id</c>).</summary>
internal sealed record ListFilter(
    int Take, VersionState? State, string? Language, string? Q, DateTimeOffset? LastUpdatedAt, Guid LastId);

/// <summary>
/// Wspólne części listy od ostatnio zmienionych (<c>UpdatedAt</c> malejąco, remis po <c>Id</c>), stronicowanej kursorem:
/// walidacja parametrów, predykat keyset i złożenie strony z kursorem. Filtry po wersjach zależą od tabeli wersji
/// (materiału albo kursu) i zostają w serwisach.
/// </summary>
internal static class AdminListing
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;
    public const int MaxQueryLength = 200;
    private const string CursorKeyFormat = "O";

    public static Result<ListFilter> Parse(string? state, string? language, string? q, string? cursor, int? limit)
    {
        if (!PageLimit.TryResolve(limit, DefaultLimit, MaxLimit, out var take))
        {
            return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr limit musi być dodatni.");
        }

        if (q?.Length > MaxQueryLength)
        {
            return Failure.BadRequest(CatalogErrors.InvalidParameter, $"Parametr q może mieć najwyżej {MaxQueryLength} znaków.");
        }

        VersionState? stateFilter = null;
        if (state is not null)
        {
            if (!EnumText.TryParse<VersionState>(state, out var parsed))
            {
                return Failure.BadRequest(CatalogErrors.InvalidParameter, $"Nieznany stan '{state}'.");
            }

            stateFilter = parsed;
        }

        DateTimeOffset? lastUpdatedAt = null;
        var lastId = Guid.Empty;
        if (cursor is not null)
        {
            if (!Cursor.TryDecode(cursor, out var key, out lastId)
                || !DateTimeOffset.TryParseExact(key, CursorKeyFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedAt))
            {
                return Failure.BadRequest(CatalogErrors.InvalidCursor, "Kursor jest nieczytelny.");
            }

            lastUpdatedAt = parsedAt;
        }

        return new ListFilter(take, stateFilter, language, q, lastUpdatedAt, lastId);
    }

    /// <summary>Wiersze po pozycji kursora (jeśli jest), w kolejności listy.</summary>
    public static IQueryable<T> Ordered<T>(IQueryable<T> query, ListFilter filter) where T : class, IListedParent
    {
        if (filter.LastUpdatedAt is { } lastUpdatedAt)
        {
            var lastId = filter.LastId;
            query = query.Where(c => c.UpdatedAt < lastUpdatedAt || (c.UpdatedAt == lastUpdatedAt && c.Id.CompareTo(lastId) > 0));
        }

        return query.OrderByDescending(c => c.UpdatedAt).ThenBy(c => c.Id);
    }

    /// <summary>Pobiera stronę (<c>Take + 1</c> wierszy) i kursor następnej strony, jeśli jest następna.</summary>
    public static async Task<(List<T> Page, string? NextCursor)> PageAsync<T>(IQueryable<T> ordered, int take, CancellationToken ct)
        where T : class, IListedParent
    {
        var rows = await ordered.Take(take + 1).ToListAsync(ct);
        var page = rows.Take(take).ToList();
        var next = rows.Count > take ? Cursor.Encode(page[^1].UpdatedAt.ToString(CursorKeyFormat, CultureInfo.InvariantCulture), page[^1].Id) : null;
        return (page, next);
    }
}
