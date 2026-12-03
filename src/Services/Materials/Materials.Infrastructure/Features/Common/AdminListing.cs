using System.Globalization;
using Materials.Application.Common;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Infrastructure.Features.Common;

internal sealed record ListFilter(
    int Take, VersionState? State, LanguageCode? Language, string? Q, DateTimeOffset? LastUpdatedAt, Guid LastId);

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

        if (!QueryParameter.Optional(language, "language", LanguageCode.Create).TryGetValue(out var languageFilter, out var invalidLanguage)) return invalidLanguage;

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

        return new ListFilter(take, stateFilter, languageFilter, q, lastUpdatedAt, lastId);
    }

    public static string CursorAfter(DateTimeOffset updatedAt, Guid id)
        => Cursor.Encode(updatedAt.ToString(CursorKeyFormat, CultureInfo.InvariantCulture), id);
}
