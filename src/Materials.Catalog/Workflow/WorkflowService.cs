using Materials.Catalog.Common;
using Materials.Catalog.Conversion;
using Materials.Catalog.Courses;
using Materials.Catalog.Entities;
using Materials.Contracts;
using Materials.Shared.Outbox;
using Materials.Shared.Results;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Workflow;

/// <summary>Wynik przejścia: nowy stan, <c>PublishedAt</c> i <c>rowVersion</c> wersji.</summary>
public sealed record TransitionResult(Guid VersionId, string State, DateTimeOffset? PublishedAt, string RowVersion);

/// <summary>
/// Obieg wersji materiału i wersji kursu. Każde przejście to jedna transakcja: wersja jest zajmowana warunkowym UPDATE-em
/// na oczekiwanym stanie, potem powstają wiersz dziennika, skutki uboczne i wiadomość outboxa. Przy publikacji
/// ostatecznym arbitrem jest filtrowany indeks unikalny (jedna opublikowana wersja na rodzica i język), a zajęcie
/// sprawdza dodatkowo <c>rowVersion</c>, z którego policzono blokady i zdarzenie. Część zależną od rodzaju podmiotu
/// (zapytania, blokady, zdarzenia) dostarcza <see cref="IWorkflowSubject"/>; tabela przejść jest wspólna.
/// </summary>
public sealed class WorkflowService(CatalogDbContext db)
{
    public const int MaxCommentLength = 2000;
    public const string SupersededComment = "superseded";

    private readonly IWorkflowSubject _content = new ContentWorkflowSubject(db);
    private readonly IWorkflowSubject _course = new CourseWorkflowSubject(db);

    public Task<Result<TransitionResult>> TransitionAsync(
        Guid versionId, VersionState to, string? comment, string userId, string role, CancellationToken ct)
        => TransitionAsync(_content, versionId, to, comment, userId, role, ct);

    public Task<Result<TransitionResult>> TransitionCourseAsync(
        Guid versionId, VersionState to, string? comment, string userId, string role, CancellationToken ct)
        => TransitionAsync(_course, versionId, to, comment, userId, role, ct);

    /// <summary>Także odczyty przed transakcją (wersja, migawka publikacji) mogą paść ofiarą zakleszczenia z zapisem: to 409, nie 500.</summary>
    private async Task<Result<TransitionResult>> TransitionAsync(
        IWorkflowSubject subject, Guid versionId, VersionState to, string? comment, string userId, string role, CancellationToken ct)
    {
        try
        {
            return await TransitionCoreAsync(subject, versionId, to, comment, userId, role, ct);
        }
        catch (Exception exception) when (SqlErrors.IsConcurrencyLoss(exception))
        {
            return ConcurrencyConflict();
        }
    }

    private async Task<Result<TransitionResult>> TransitionCoreAsync(
        IWorkflowSubject subject, Guid versionId, VersionState to, string? comment, string userId, string role, CancellationToken ct)
    {
        var head = await subject.FindAsync(versionId, ct);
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

        PublishSnapshot? snapshot = null;
        if (to == VersionState.Published)
        {
            var prepared = await subject.PrepareToPublishAsync(head, ct);
            if (!prepared.IsSuccess)
            {
                return prepared.Failure!;
            }

            snapshot = prepared.Value;
        }

        return await RunAsync(subject, head, to, text, userId, snapshot, ct);
    }

    private async Task<Result<TransitionResult>> RunAsync(
        IWorkflowSubject subject, WorkflowHead head, VersionState to, string? comment, string userId, PublishSnapshot? snapshot, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Współdzielona blokada wiersza rodzica do końca transakcji: przejścia nie wykluczają się nawzajem
        // (o wygranej publikacji decyduje indeks), ale miękkie usunięcie czeka na trwające przejścia, a przejście
        // rozpoczęte po usunięciu widzi rodzica jako nieistniejącego.
        if (!await subject.LockParentAsync(head.ParentId, ct))
        {
            return Failure.NotFound($"Wersja {head.Id} nie istnieje.");
        }

        // Czas bazy, nie aplikacji: z PublishedAt i WorkflowLog.At korzysta synchronizacja, której token to czas bazy.
        var now = await DatabaseClock.UtcNowAsync(db, ct);
        var from = head.State;

        // Poprzednia opublikowana wersja schodzi do withdrawn przed publikacją nowej, żeby indeks unikalny
        // nie był naruszony w trakcie transakcji.
        if (to == VersionState.Published)
        {
            var previous = await subject.PublishedPeersAsync(head, ct);
            if (previous.Count > 0)
            {
                if (await subject.WithdrawPublishedAsync(previous, ct) != previous.Count)
                {
                    return ConcurrencyConflict();
                }

                foreach (var id in previous)
                {
                    WorkflowLogs.Add(db, subject.Kind, id, VersionState.Published, VersionState.Withdrawn, userId, now, SupersededComment);
                }
            }
        }

        // Publikacja zajmuje wersję także po rowVersion migawki, z której powstały guardy i zdarzenie.
        var claimed = await subject.ClaimAsync(head.Id, from, to, now, comment, snapshot?.RowVersion, ct);
        if (claimed == 0)
        {
            return snapshot is not null && await subject.StateOfAsync(head.Id, ct) == from
                ? ConcurrencyConflict()
                : InvalidTransition(from, to);
        }

        WorkflowLogs.Add(db, subject.Kind, head.Id, from, to, userId, now, comment);
        if (snapshot is not null)
        {
            db.AddOutbox(snapshot.PublishedEvent(now));
        }
        else if (to == VersionState.Withdrawn)
        {
            db.AddOutbox(subject.WithdrawnEvent(head, now));
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var (rowVersion, publishedAt) = await subject.ReadRowAsync(head.Id, ct);
        return new TransitionResult(head.Id, EnumText.ToText(to), publishedAt, Convert.ToBase64String(rowVersion));
    }

    private static Failure InvalidTransition(VersionState from, VersionState to)
        => Failure.Conflict(CatalogErrors.InvalidTransition,
            $"Przejście ze stanu {EnumText.ToText(from)} do {EnumText.ToText(to)} nie jest dozwolone.");

    private static Failure ConcurrencyConflict()
        => Failure.Conflict(CatalogErrors.ConcurrencyConflict, "Wersję zmienił w międzyczasie ktoś inny. Odśwież ją i spróbuj ponownie.");
}

/// <summary>Zapis dziennika obiegu — wspólny dla wersji materiału i wersji kursu.</summary>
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
