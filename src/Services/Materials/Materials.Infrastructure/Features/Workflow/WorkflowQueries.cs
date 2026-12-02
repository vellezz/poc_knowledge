using System.Globalization;
using Materials.Application.Common;
using Materials.Application.Editorial;
using Materials.Application.Features.ContentVersions.CompareVersions;
using Materials.Application.Features.ContentVersions.GetVersion;
using Materials.Application.Features.ContentVersions.ListReviewDue;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.Infrastructure.Features.Versions;
using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Workflow;

/// <summary>Odczyty obiegu dla panelu: dziennik wersji, lista do przeglądu, porównanie wersji.</summary>
public sealed class WorkflowQueries(MaterialsReadDbContext db, ContentVersionQueries versions, TimeProvider clock)
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;
    private const string DateFormat = "yyyy-MM-dd";

    public async Task<Result<IReadOnlyList<WorkflowLogItem>>> LogAsync(Guid versionId, CancellationToken ct)
    {
        var exists = (from v in db.ContentVersions
                      join c in db.Contents on v.ContentId equals c.Id
                      where v.Id == versionId
                      select v.Id).AnyAsync(ct);
        return await ReadLogAsync(versionId, SubjectKind.Content, exists, ct);
    }

    /// <summary>Dziennik wersji kursu; wersje usuniętych kursów są niewidoczne.</summary>
    public async Task<Result<IReadOnlyList<WorkflowLogItem>>> CourseLogAsync(Guid versionId, CancellationToken ct)
    {
        var exists = (from v in db.CourseVersions
                      join c in db.Courses on v.CourseId equals c.Id
                      where v.Id == versionId
                      select v.Id).AnyAsync(ct);
        return await ReadLogAsync(versionId, SubjectKind.Course, exists, ct);
    }

    /// <summary>Wiersze dziennika od najstarszego; remis czasu rozstrzyga <c>Id</c> (kolejność tworzenia).</summary>
    private async Task<Result<IReadOnlyList<WorkflowLogItem>>> ReadLogAsync(Guid versionId, SubjectKind kind, Task<bool> exists, CancellationToken ct)
    {
        if (!await exists)
        {
            return Failure.NotFound($"Wersja {versionId} nie istnieje.");
        }

        var rows = await db.WorkflowLogs.AsNoTracking()
            .Where(l => l.VersionId == versionId && l.SubjectKind == kind)
            .OrderBy(l => l.At).ThenBy(l => l.Id).ToListAsync(ct);
        return Result<IReadOnlyList<WorkflowLogItem>>.Success([.. rows.Select(l => new WorkflowLogItem(
            l.FromState is { } from ? EnumText.ToText(from) : null, EnumText.ToText(l.ToState), l.UserId, l.At, l.Comment))]);
    }

    /// <summary>Opublikowane wersje żywych materiałów z terminem przeglądu do daty <paramref name="before"/> włącznie, od najstarszego terminu.</summary>
    public async Task<Result<Page<ReviewDueItem>>> ReviewDueAsync(string? before, string? cursor, int? limit, CancellationToken ct)
    {
        if (!PageLimit.TryResolve(limit, DefaultLimit, MaxLimit, out var take))
        {
            return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr limit musi być dodatni.");
        }

        var until = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (before is not null && !TryParseDate(before, out until))
        {
            return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr before to data w formacie RRRR-MM-DD.");
        }

        var query =
            from v in db.ContentVersions
            join c in db.Contents on v.ContentId equals c.Id
            where v.State == VersionState.Published && v.ReviewDueAt != null && v.ReviewDueAt <= until
            select new { v.ContentId, c.Slug, v.Id, v.Language, v.Title, ReviewDueAt = v.ReviewDueAt!.Value };
        if (cursor is not null)
        {
            if (!Cursor.TryDecode(cursor, out var key, out var lastId) || !TryParseDate(key, out var lastDue))
            {
                return Failure.BadRequest(CatalogErrors.InvalidCursor, "Kursor jest nieczytelny.");
            }

            query = query.Where(r => r.ReviewDueAt > lastDue || (r.ReviewDueAt == lastDue && r.Id.CompareTo(lastId) > 0));
        }

        var rows = await query.OrderBy(r => r.ReviewDueAt).ThenBy(r => r.Id).Take(take + 1).ToListAsync(ct);
        var page = rows.Take(take).ToList();
        var next = rows.Count > take ? Cursor.Encode(page[^1].ReviewDueAt.ToString(DateFormat, CultureInfo.InvariantCulture), page[^1].Id) : null;
        return new Page<ReviewDueItem>(
            [.. page.Select(r => new ReviewDueItem(r.ContentId, r.Slug, r.Id, r.Language, r.Title, r.ReviewDueAt))], next);
    }

    /// <summary>Dwie wersje tego samego materiału w pełnym kształcie <c>GET /v1/editorial/versions/{id}</c>.</summary>
    public async Task<Result<VersionComparison>> CompareAsync(Guid leftId, Guid rightId, CancellationToken ct)
    {
        var left = await versions.GetAsync(leftId, ct);
        if (!left.IsSuccess)
        {
            return left.Failure!;
        }

        var right = await versions.GetAsync(rightId, ct);
        if (!right.IsSuccess)
        {
            return right.Failure!;
        }

        return left.Value.ContentId == right.Value.ContentId
            ? new VersionComparison(left.Value, right.Value)
            : Failure.BadRequest(CatalogErrors.DifferentContent, "Porównywane wersje muszą należeć do tego samego materiału.");
    }

    private static bool TryParseDate(string text, out DateOnly date)
        => DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}
