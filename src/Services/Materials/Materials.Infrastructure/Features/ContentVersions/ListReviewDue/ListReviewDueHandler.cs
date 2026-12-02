using System.Globalization;
using Materials.Application.Common;
using Materials.Application.Features.ContentVersions.ListReviewDue;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ListReviewDueQuery = Materials.Application.Features.ContentVersions.ListReviewDue.ListReviewDue;

namespace Materials.Infrastructure.Features.ContentVersions.ListReviewDue;

internal sealed class ListReviewDueHandler(MaterialsDbContext db, TimeProvider clock) : IRequestHandler<ListReviewDueQuery, Result<Page<ReviewDueItem>>>
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;
    private const string DateFormat = "yyyy-MM-dd";

    public async Task<Result<Page<ReviewDueItem>>> Handle(ListReviewDueQuery query, CancellationToken cancellationToken)
    {
        if (!PageLimit.TryResolve(query.Limit, DefaultLimit, MaxLimit, out var take))
            return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr limit musi być dodatni.");
        var until = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (query.Before is not null && !TryParseDate(query.Before, out until))
            return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr before to data w formacie RRRR-MM-DD.");
        var due =
            from v in db.ContentVersions.AsNoTracking()
            join c in db.Contents on v.ContentId equals c.Id
            where !c.IsDeleted && v.State == VersionState.Published && v.ReviewDueAt != null && v.ReviewDueAt <= until
            select new { v.ContentId, c.Slug, v.Id, v.Language, v.Title, ReviewDueAt = v.ReviewDueAt!.Value };
        if (query.Cursor is not null)
        {
            if (!Cursor.TryDecode(query.Cursor, out var key, out var lastId) || !TryParseDate(key, out var lastDue))
                return Failure.BadRequest(CatalogErrors.InvalidCursor, "Kursor jest nieczytelny.");
            due = due.Where(r => r.ReviewDueAt > lastDue || (r.ReviewDueAt == lastDue && ((Guid)(object)r.Id).CompareTo(lastId) > 0));
        }

        var rows = await due.OrderBy(r => r.ReviewDueAt).ThenBy(r => r.Id).Take(take + 1).ToListAsync(cancellationToken);
        var page = rows.Take(take).ToList();
        var next = rows.Count > take ? Cursor.Encode(page[^1].ReviewDueAt.ToString(DateFormat, CultureInfo.InvariantCulture), page[^1].Id.Value) : null;
        return new Page<ReviewDueItem>(
            [.. page.Select(r => new ReviewDueItem(r.ContentId.Value, r.Slug.Value, r.Id.Value, r.Language.Value, r.Title, r.ReviewDueAt))], next);
    }

    private static bool TryParseDate(string text, out DateOnly date)
        => DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}
