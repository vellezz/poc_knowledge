using System.Globalization;
using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.Versions;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Application.Workflow;

public sealed record WorkflowLogItem(string? FromState, string ToState, string UserId, DateTimeOffset At, string? Comment);

public sealed record ReviewDueItem(Guid ContentId, string Slug, Guid VersionId, string Language, string Title, DateOnly ReviewDueAt);

public sealed record VersionComparison(VersionDetail Left, VersionDetail Right);

/// <summary>Odczyty obiegu dla panelu: dziennik wersji, lista do przeglądu, porównanie wersji.</summary>
public sealed class WorkflowQueries(CatalogDbContext db, ContentVersionService versions, TimeProvider clock)
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;
    private const string DateFormat = "yyyy-MM-dd";

    public async Task<Result<IReadOnlyList<WorkflowLogItem>>> LogAsync(Guid versionId, CancellationToken ct)
        => await ReadLogAsync(versionId, SubjectKind.Content, db.ContentVersions.AnyAsync(v => v.Id == versionId && !v.Content.IsDeleted, ct), ct);

    /// <summary>Dziennik wersji kursu; wersje usuniętych kursów są niewidoczne.</summary>
    public async Task<Result<IReadOnlyList<WorkflowLogItem>>> CourseLogAsync(Guid versionId, CancellationToken ct)
        => await ReadLogAsync(versionId, SubjectKind.Course, db.CourseVersions.AnyAsync(v => v.Id == versionId && !v.Course.IsDeleted, ct), ct);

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

        var query = db.ContentVersions.AsNoTracking()
            .Where(v => v.State == VersionState.Published && !v.Content.IsDeleted && v.ReviewDueAt != null && v.ReviewDueAt <= until);
        if (cursor is not null)
        {
            if (!Cursor.TryDecode(cursor, out var key, out var lastId) || !TryParseDate(key, out var lastDue))
            {
                return Failure.BadRequest(CatalogErrors.InvalidCursor, "Kursor jest nieczytelny.");
            }

            query = query.Where(v => v.ReviewDueAt > lastDue || (v.ReviewDueAt == lastDue && v.Id.CompareTo(lastId) > 0));
        }

        var rows = await query.OrderBy(v => v.ReviewDueAt).ThenBy(v => v.Id).Take(take + 1)
            .Select(v => new { v.ContentId, v.Content.Slug, v.Id, v.Language, v.Title, ReviewDueAt = v.ReviewDueAt!.Value })
            .ToListAsync(ct);
        var page = rows.Take(take).ToList();
        var next = rows.Count > take ? Cursor.Encode(page[^1].ReviewDueAt.ToString(DateFormat, CultureInfo.InvariantCulture), page[^1].Id) : null;
        return new Page<ReviewDueItem>(
            [.. page.Select(r => new ReviewDueItem(r.ContentId, r.Slug, r.Id, r.Language, r.Title, r.ReviewDueAt))], next);
    }

    /// <summary>Dwie wersje tego samego materiału w pełnym kształcie <c>GET /admin/versions/{id}</c>.</summary>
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
