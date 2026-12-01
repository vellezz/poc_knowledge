using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Application;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Workflow;

/// <summary>
/// Przejście wersji (materiału albo kursu) w jednej transakcji. Przed transakcją: migawka wersji i żywego rodzica, plan
/// przejścia z tabeli obiegu (dozwolone, uprawnienie, komentarz) i przy publikacji blokady publikacji. W transakcji:
/// współdzielona blokada rodzica, przy publikacji zdjęcie poprzedniej opublikowanej wersji linii, zajęcie wersji
/// warunkowym UPDATE-em na oczekiwanym stanie (przy publikacji także na <c>rowVersion</c> migawki), potem skutki w agregacie,
/// a dziennik i outbox zapisuje jednostka pracy. Ostatecznym arbitrem publikacji jest filtrowany indeks unikalny
/// (jedna opublikowana wersja na rodzica i język).
/// </summary>
internal abstract class EditorialTransitionHandler<TVersion, TId, TParent, TParentId>(
    IEditorialParentRepository<TParent, TParentId> parents,
    IEditorialVersionRepository<TVersion, TId, TParentId> versions,
    ICatalogUnitOfWork unitOfWork,
    IPersistenceErrors persistence,
    TimeProvider clock)
    where TVersion : EditorialVersion<TId>
    where TId : struct, IEquatable<TId>, IStronglyTypedId
    where TParent : class
    where TParentId : struct
{
    protected abstract TParentId ParentOf(TVersion version);

    /// <summary>Blokady publikacji (kolejność guardów jest częścią kontraktu); <c>null</c>, gdy wersję wolno opublikować.</summary>
    protected abstract Task<Failure?> CheckPublicationAsync(TVersion version, CancellationToken ct);

    protected abstract void Apply(TVersion version, WorkflowStep step, TParent parent, IReadOnlyCollection<TId> superseded, DateTimeOffset now);

    /// <summary>Także odczyty przed transakcją (migawka, blokady publikacji) mogą paść ofiarą zakleszczenia z zapisem: to 409, nie 500.</summary>
    protected async Task<Result<TransitionResult>> TransitionAsync(TId versionId, string? to, string? comment, EditorialActor actor, CancellationToken ct)
    {
        var target = TransitionTarget.Parse(to);
        if (!target.IsSuccess)
        {
            return target.Failure!;
        }

        try
        {
            return await RunAsync(versionId, target.Value, comment, actor, ct);
        }
        catch (Exception exception) when (persistence.IsConcurrencyLoss(exception))
        {
            return EditorialWorkflow.ConcurrencyConflict();
        }
    }

    private async Task<Result<TransitionResult>> RunAsync(TId versionId, VersionState to, string? comment, EditorialActor actor, CancellationToken ct)
    {
        // Dwa osobne odczyty (wersja, potem żywy rodzic), bez złączenia: odczyt wersji nie trzyma blokady, gdy czeka na wiersz
        // rodzica zajęty przez zapis szkicu (rodzic -> wersja), więc nie może z nim wejść w zakleszczenie.
        var version = await versions.FindAsync(versionId, ct);
        var parent = version is null ? null : await parents.FindAsync(ParentOf(version), ct);
        if (version is null || parent is null)
        {
            return NotFound(versionId);
        }

        var planned = version.PlanTransition(to, actor, comment);
        if (!planned.IsSuccess)
        {
            return planned.Failure!;
        }

        var step = planned.Value;
        if (step.To == VersionState.Published && await CheckPublicationAsync(version, ct) is { } blocked)
        {
            return blocked;
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);

        // Współdzielona blokada wiersza rodzica do końca transakcji: przejścia nie wykluczają się nawzajem
        // (o wygranej publikacji decyduje indeks), ale miękkie usunięcie czeka na trwające przejścia, a przejście
        // rozpoczęte po usunięciu widzi rodzica jako nieistniejącego.
        if (!await parents.LockSharedAsync(ParentOf(version), ct))
        {
            return NotFound(versionId);
        }

        var now = clock.GetUtcNow();

        // Poprzednia opublikowana wersja schodzi do withdrawn przed publikacją nowej, żeby indeks unikalny
        // nie był naruszony w trakcie transakcji.
        IReadOnlyList<TId> superseded = [];
        if (step.To == VersionState.Published)
        {
            if (await versions.SupersedePublishedAsync(version, ct) is not { } withdrawn)
            {
                return EditorialWorkflow.ConcurrencyConflict();
            }

            superseded = withdrawn;
        }

        if (!await versions.TryClaimTransitionAsync(version, step, now, ct))
        {
            return step.Transition.RequiresUnchangedContent && await versions.FindStateAsync(versionId, ct) == step.From
                ? EditorialWorkflow.ConcurrencyConflict()
                : EditorialWorkflow.InvalidTransition(step.From, step.To);
        }

        Apply(version, step, parent, superseded, now);
        await unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var stamp = await versions.ReadStampAsync(versionId, ct);
        return new TransitionResult(versionId.Value, EnumText.ToText(step.To), stamp.PublishedAt, Convert.ToBase64String(stamp.RowVersion));
    }

    private static Failure NotFound(TId versionId) => Failure.NotFound($"Wersja {versionId.Value} nie istnieje.");
}
