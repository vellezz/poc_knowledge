using Materials.Catalog.Common;
using Materials.Catalog.Conversion;
using Materials.Catalog.Entities;
using Materials.Contracts;
using Materials.Shared.Outbox;
using Materials.Shared.Results;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Workflow;

/// <summary>Wynik przejścia: nowy stan, <c>PublishedAt</c> i <c>rowVersion</c> wersji.</summary>
public sealed record TransitionResult(Guid VersionId, string State, DateTimeOffset? PublishedAt, string RowVersion);

/// <summary>
/// Obieg wersji materiału. Każde przejście to jedna transakcja: wersja jest zajmowana warunkowym UPDATE-em na
/// oczekiwanym stanie, potem powstają wiersz dziennika, skutki uboczne i wiadomość outboxa. Przy publikacji
/// ostatecznym arbitrem jest filtrowany indeks unikalny (jedna opublikowana wersja na materiał i język).
/// </summary>
public sealed class WorkflowService(CatalogDbContext db, TimeProvider clock)
{
    public const int MaxCommentLength = 2000;
    public const string SupersededComment = "superseded";

    public async Task<Result<TransitionResult>> TransitionAsync(
        Guid versionId, VersionState to, string? comment, string userId, string role, CancellationToken ct)
    {
        var head = await db.ContentVersions.AsNoTracking()
            .Where(v => v.Id == versionId && !v.Content.IsDeleted)
            .Select(v => new Head(v.Id, v.ContentId, v.Language, v.State, v.Content.Slug, v.Content.Type))
            .SingleOrDefaultAsync(ct);
        if (head is null)
        {
            return Failure.NotFound($"Wersja {versionId} nie istnieje.");
        }

        var transition = Transitions.Find(head.State, to);
        if (transition is null)
        {
            return InvalidTransition(head.State, to);
        }

        if (!transition.Roles.Contains(role))
        {
            return Failure.Forbidden($"Rola '{role}' nie może przenieść wersji ze stanu {EnumText.ToText(head.State)} do {EnumText.ToText(to)}.");
        }

        var text = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (transition.RequiresComment && text is null)
        {
            return Failure.Validation(ValidationError.ForField("comment", CatalogErrors.Required, "Odrzucenie wymaga komentarza."));
        }

        if (text?.Length > MaxCommentLength)
        {
            return Failure.Validation(ValidationError.ForField("comment", CatalogErrors.TooLong, $"Komentarz może mieć najwyżej {MaxCommentLength} znaków."));
        }

        ContentVersion? full = null;
        if (to == VersionState.Published)
        {
            full = await db.ContentVersions.AsNoTracking()
                .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.People).Include(v => v.Sources)
                .Include(v => v.FollowUps).Include(v => v.References).Include(v => v.Media)
                .AsSplitQuery()
                .SingleOrDefaultAsync(v => v.Id == versionId, ct);
            if (full is null)
            {
                return Failure.NotFound($"Wersja {versionId} nie istnieje.");
            }

            if (full.State == VersionState.Approved && await PublishGuards.CheckAsync(db, full, ct) is { } blocked)
            {
                return blocked;
            }
        }

        try
        {
            return await RunAsync(head, to, text, userId, full, ct);
        }
        catch (Exception exception) when (SqlErrors.IsConcurrencyLoss(exception))
        {
            return ConcurrencyConflict();
        }
    }

    private async Task<Result<TransitionResult>> RunAsync(Head head, VersionState to, string? comment, string userId, ContentVersion? full, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Współdzielona blokada wiersza materiału do końca transakcji: przejścia nie wykluczają się nawzajem
        // (o wygranej publikacji decyduje indeks), ale miękkie usunięcie czeka na trwające przejścia, a przejście
        // rozpoczęte po usunięciu widzi materiał jako nieistniejący.
        var alive = await db.Database
            .SqlQuery<int>($"SELECT 1 AS [Value] FROM [catalog].[contx_content] WITH (HOLDLOCK) WHERE [contx_id] = {head.ContentId} AND [contx_is_deleted] = 0")
            .ToListAsync(ct);
        if (alive.Count == 0)
        {
            return Failure.NotFound($"Wersja {head.Id} nie istnieje.");
        }

        var now = clock.GetUtcNow();
        var from = head.State;

        // Poprzednia opublikowana wersja schodzi do withdrawn przed publikacją nowej, żeby indeks unikalny
        // nie był naruszony w trakcie transakcji.
        if (to == VersionState.Published)
        {
            var previous = await db.ContentVersions
                .Where(v => v.ContentId == head.ContentId && v.Language == head.Language && v.State == VersionState.Published && v.Id != head.Id)
                .Select(v => v.Id).ToListAsync(ct);
            if (previous.Count > 0)
            {
                var withdrawn = await db.ContentVersions.Where(v => previous.Contains(v.Id) && v.State == VersionState.Published)
                    .ExecuteUpdateAsync(s => s.SetProperty(v => v.State, VersionState.Withdrawn), ct);
                if (withdrawn != previous.Count)
                {
                    return ConcurrencyConflict();
                }

                foreach (var id in previous)
                {
                    WorkflowLogs.Add(db, SubjectKind.Content, id, VersionState.Published, VersionState.Withdrawn, userId, now, SupersededComment);
                }
            }
        }

        var claimed = await db.ContentVersions.Where(v => v.Id == head.Id && v.State == from)
            .ExecuteUpdateAsync(s =>
            {
                s.SetProperty(v => v.State, to);
                if (to == VersionState.Published)
                {
                    s.SetProperty(v => v.PublishedAt, (DateTimeOffset?)now);
                }

                if (from == VersionState.InReview && to == VersionState.Draft)
                {
                    s.SetProperty(v => v.ReviewComment, comment);
                }
                else if (from == VersionState.Draft && to == VersionState.InReview)
                {
                    s.SetProperty(v => v.ReviewComment, (string?)null);
                }
            }, ct);
        if (claimed == 0)
        {
            return InvalidTransition(from, to);
        }

        WorkflowLogs.Add(db, SubjectKind.Content, head.Id, from, to, userId, now, comment);
        if (to == VersionState.Published)
        {
            db.AddOutbox(WorkflowEvents.Published(head.ContentId, head.Slug, head.Type, full!, now));
        }
        else if (to == VersionState.Withdrawn)
        {
            db.AddOutbox(WorkflowEvents.Withdrawn(head.ContentId, head.Slug, head.Id, head.Language, now));
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var row = await db.ContentVersions.AsNoTracking().Where(v => v.Id == head.Id)
            .Select(v => new { v.RowVersion, v.PublishedAt }).SingleAsync(ct);
        return new TransitionResult(head.Id, EnumText.ToText(to), row.PublishedAt, Convert.ToBase64String(row.RowVersion));
    }

    private static Failure InvalidTransition(VersionState from, VersionState to)
        => Failure.Conflict(CatalogErrors.InvalidTransition,
            $"Przejście ze stanu {EnumText.ToText(from)} do {EnumText.ToText(to)} nie jest dozwolone.");

    private static Failure ConcurrencyConflict()
        => Failure.Conflict(CatalogErrors.ConcurrencyConflict, "Wersję zmienił w międzyczasie ktoś inny. Odśwież ją i spróbuj ponownie.");

    private sealed record Head(Guid Id, Guid ContentId, string Language, VersionState State, string Slug, ContentType Type);
}

/// <summary>Zapis dziennika obiegu — wspólny dla wersji materiału i (później) wersji kursu.</summary>
internal static class WorkflowLogs
{
    public static void Add(
        CatalogDbContext db, SubjectKind subject, Guid versionId, VersionState? from, VersionState to,
        string userId, DateTimeOffset at, string? comment)
        => db.WorkflowLogs.Add(new WorkflowLog
        {
            Id = Guid.CreateVersion7(), VersionId = versionId, SubjectKind = subject,
            FromState = from, ToState = to, UserId = userId, At = at, Comment = comment,
        });
}

/// <summary>Zdarzenia domenowe wersji materiału (D6: <c>ContentWithdrawn</c> tylko przy jawnym wycofaniu albo usunięciu).</summary>
internal static class WorkflowEvents
{
    public static ContentPublished Published(Guid contentId, string slug, ContentType type, ContentVersion version, DateTimeOffset at) => new(
        Guid.NewGuid(), at, contentId, slug, version.Id, version.Language, EnumText.ToText(type),
        [.. version.Experiences.Select(e => e.ExperienceCode).Order(StringComparer.Ordinal)],
        [.. version.Tags.Select(t => t.TagCode).Order(StringComparer.Ordinal)],
        version.IsMajorChange);

    public static ContentWithdrawn Withdrawn(Guid contentId, string slug, Guid versionId, string language, DateTimeOffset at)
        => new(Guid.NewGuid(), at, contentId, slug, versionId, language);
}
