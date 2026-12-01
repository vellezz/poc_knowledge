using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.Features.Versions;
using Materials.Catalog.Application.Features.Workflow;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Workflow;
using Materials.Catalog.Domain.CourseVersions;
using Materials.Catalog.Domain.Courses;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Courses;

/// <summary>
/// Zapis szkicu kursu w jednej transakcji: walidacja pól, sprawdzenie wskazanych kodów i materiałów, potem
/// <see cref="CourseVersion.Revise"/> i zapis w kolejności blokad <see cref="DraftSave{TVersion, TId, TParent, TParentId}"/>
/// (dotknięcie żywego kursu, zajęcie wiersza wersji po <c>rowVersion</c> klienta, kolekcje). Przy błędach nic się nie zmienia.
/// </summary>
internal sealed class SaveCourseVersionHandler(
    ICourseRepository courses, ICourseVersionRepository versions, IReferenceDirectory directory,
    ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence, TimeProvider clock)
    : IRequestHandler<SaveCourseVersion, Result<CourseSaveResult>>
{
    private readonly DraftSave<CourseVersion, CourseVersionId, Course, CourseId> _save = new(courses, versions, unitOfWork, persistence, clock);

    public async Task<Result<CourseSaveResult>> Handle(SaveCourseVersion request, CancellationToken ct)
    {
        // Odczyt wersji i żywości rodzica to osobne polecenia, nie złączenie (kolejność blokad rodzic -> wersja).
        var version = await versions.FindForRevisionAsync(CourseVersionId.From(request.VersionId), ct);
        if (version is null || !await courses.ExistsAsync(version.CourseId, ct))
        {
            return DraftFailures.VersionNotFound(request.VersionId);
        }

        if (EditorialWorkflow.AuthorizeSave(request.Grants.ToActor(request.UserId)) is { IsSuccess: false } forbidden)
        {
            return forbidden.Failure!;
        }

        if (version.EnsureEditable() is { IsSuccess: false } notEditable)
        {
            return notEditable.Failure!;
        }

        if (!version.RowVersion.AsSpan().SequenceEqual(request.RowVersion))
        {
            return DraftFailures.ConcurrencyConflict();
        }

        var cmd = request.Command;
        var errors = new List<ValidationError>();
        var revision = CourseCommandValidator.Validate(cmd, errors);
        if (errors.Any(e => e.Code == CatalogErrors.TooLarge))
        {
            return Failure.Validation(errors);
        }

        await DictionaryChecks.ExperiencesAndTagsAsync(directory, version.Language, cmd.Experiences, cmd.Tags, errors, ct);
        await CheckLessonsExistAsync(cmd.Modules ?? [], errors, ct);
        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

        version.Revise(revision);
        if (await _save.SaveAsync(version, version.CourseId, request.RowVersion, ct) is { } failure)
        {
            return failure;
        }

        var isStale = version.SourceVersionId is { } source
                      && TranslationStaleness.IsStale(source.Value, await versions.LineFactsAsync(version.CourseId, ct));
        return new CourseSaveResult(version.RowVersion, isStale);
    }

    /// <summary>Lekcje muszą wskazywać istniejące, nieusunięte materiały; błąd niesie ścieżkę pozycji w komendzie.</summary>
    private async Task CheckLessonsExistAsync(IReadOnlyList<CourseModuleItem> modules, List<ValidationError> errors, CancellationToken ct)
    {
        var ids = modules.Where(m => m?.Lessons is not null).SelectMany(m => m.Lessons).Distinct().ToList();
        var existing = ids.Count == 0 ? new HashSet<Guid>() : await directory.ExistingContentsAsync(ids, ct);
        for (var i = 0; i < modules.Count; i++)
        {
            var lessons = modules[i]?.Lessons ?? [];
            for (var j = 0; j < lessons.Count; j++)
            {
                if (!existing.Contains(lessons[j]))
                {
                    errors.Add(ValidationError.ForField($"modules[{i}].lessons[{j}]", CatalogErrors.UnknownContent,
                        $"Materiał {lessons[j]} nie istnieje."));
                }
            }
        }
    }
}
