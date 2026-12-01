using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.CourseVersions;
using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Courses;

/// <summary>
/// Miękkie usunięcie kursu w jednej transakcji: zajęcie wiersza kursu na początku, potem zdjęcie opublikowanych wersji
/// (z <c>CourseWithdrawn</c> na każdy język); wersje niepublikowane zostają bez zmian. Nic nie blokuje usunięcia kursu.
/// </summary>
internal sealed class DeleteCourseHandler(
    ICourseRepository courses, ICourseVersionRepository versions, ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence, TimeProvider clock)
    : IRequestHandler<DeleteCourse, Result<Done>>
{
    public async Task<Result<Done>> Handle(DeleteCourse request, CancellationToken ct)
    {
        try
        {
            return await RunAsync(request, ct);
        }
        catch (Exception exception) when (persistence.IsConcurrencyLoss(exception))
        {
            return Failure.Conflict(CatalogErrors.ConcurrencyConflict, "Kurs zmienił w międzyczasie ktoś inny. Spróbuj ponownie.");
        }
    }

    private async Task<Result<Done>> RunAsync(DeleteCourse request, CancellationToken ct)
    {
        var courseId = CourseId.From(request.CourseId);
        var course = await courses.FindAsync(courseId, ct);
        if (course is null)
        {
            return NotFound(request.CourseId);
        }

        if (EditorialWorkflow.AuthorizeDeletion(request.Grants.ToActor(request.UserId)) is { IsSuccess: false } forbidden)
        {
            return forbidden.Failure!;
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        var now = clock.GetUtcNow();

        // Zajęcie wiersza kursu na początku: czeka na trwające przejścia (trzymają blokadę współdzieloną),
        // a przejścia i zapisy zaczęte później widzą kurs jako usunięty.
        if (!await courses.TryClaimDeletionAsync(courseId, now, ct))
        {
            return NotFound(request.CourseId);
        }

        course.Delete(now);
        if (await versions.WithdrawPublishedAsync(courseId, ct) is not { } withdrawn)
        {
            return Failure.Conflict(CatalogErrors.ConcurrencyConflict, "Wersje kursu zmienił w międzyczasie ktoś inny. Spróbuj ponownie.");
        }

        course.RecordWithdrawnOnDeletion(withdrawn, request.UserId, now);
        await unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Done.Value;
    }

    private static Failure NotFound(Guid courseId) => Failure.NotFound($"Kurs {courseId} nie istnieje.");
}
