using System.Globalization;
using Materials.Application.Common;
using Materials.Application.Features.ContentVersions.ListReviewDue;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.ContentVersions;

/// <summary>
/// Opublikowane wersje żywych materiałów z terminem przeglądu do daty <c>before</c> włącznie (domyślnie dziś), od
/// najstarszego terminu; kursor to (termin, <c>Id</c> wersji).
/// </summary>
internal sealed class ListReviewDueHandler(MaterialsReadDbContext db, TimeProvider clock) : IRequestHandler<ListReviewDue, Result<Page<ReviewDueItem>>>
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;
    private const string DateFormat = "yyyy-MM-dd";

    public async Task<Result<Page<ReviewDueItem>>> Handle(ListReviewDue query, CancellationToken cancellationToken)
    {
        if (!PageLimit.TryResolve(query.Limit, DefaultLimit, MaxLimit, out var take))
            return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr limit musi być dodatni.");
        var until = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (query.Before is not null && !TryParseDate(query.Before, out until))
            return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr before to data w formacie RRRR-MM-DD.");
        var due =
            from v in db.ContentVersions
            join c in db.Contents on v.ContentId equals c.Id
            where v.State == VersionState.Published && v.ReviewDueAt != null && v.ReviewDueAt <= until
            select new { v.ContentId, c.Slug, v.Id, v.Language, v.Title, ReviewDueAt = v.ReviewDueAt!.Value };
        if (query.Cursor is not null)
        {
            if (!Cursor.TryDecode(query.Cursor, out var key, out var lastId) || !TryParseDate(key, out var lastDue))
                return Failure.BadRequest(CatalogErrors.InvalidCursor, "Kursor jest nieczytelny.");
            due = due.Where(r => r.ReviewDueAt > lastDue || (r.ReviewDueAt == lastDue && r.Id.CompareTo(lastId) > 0));
        }

        var rows = await due.OrderBy(r => r.ReviewDueAt).ThenBy(r => r.Id).Take(take + 1).ToListAsync(cancellationToken);
        var page = rows.Take(take).ToList();
        var next = rows.Count > take ? Cursor.Encode(page[^1].ReviewDueAt.ToString(DateFormat, CultureInfo.InvariantCulture), page[^1].Id) : null;
        return new Page<ReviewDueItem>([.. page.Select(r => new ReviewDueItem(r.ContentId, r.Slug, r.Id, r.Language.Value, r.Title, r.ReviewDueAt))], next);
    }

    private static bool TryParseDate(string text, out DateOnly date)
        => DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}
