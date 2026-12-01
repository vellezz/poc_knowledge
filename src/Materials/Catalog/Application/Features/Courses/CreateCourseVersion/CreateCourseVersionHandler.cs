using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.Features.Versions;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.CourseVersions;
using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Courses;

/// <summary>
/// Nowy szkic kursu w linii języka: <c>VersionNo</c> o jeden większy od najwyższego w tym języku, z wersji źródłowej kopia
/// albo tłumaczenie (<see cref="CourseVersion.StartDraft"/>). W linii może być najwyżej jedna otwarta wersja; wyścig dwóch
/// utworzeń rozstrzyga indeks unikalny numeru wersji.
/// </summary>
internal sealed class CreateCourseVersionHandler(
    ICourseRepository courses, ICourseVersionRepository versions, IReferenceDirectory directory,
    ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence, TimeProvider clock)
    : IRequestHandler<CreateCourseVersion, Result<CourseVersionCreated>>
{
    public async Task<Result<CourseVersionCreated>> Handle(CreateCourseVersion request, CancellationToken ct)
    {
        var courseId = CourseId.From(request.CourseId);
        if (!await courses.ExistsAsync(courseId, ct))
        {
            return Failure.NotFound($"Kurs {request.CourseId} nie istnieje.");
        }

        var language = string.IsNullOrWhiteSpace(request.Language) ? null : await directory.FindLanguageAsync(request.Language, ct);
        if (language is not { } languageCode)
        {
            return Failure.Validation(ValidationError.ForField("language", CatalogErrors.UnknownLanguage, $"Język '{request.Language}' nie istnieje w słowniku."));
        }

        CourseVersion? source = null;
        if (request.FromVersionId is { } sourceId)
        {
            source = await versions.FindAsync(CourseVersionId.From(sourceId), ct);
            if (source is null || source.CourseId != courseId)
            {
                return Failure.Validation(ValidationError.ForField("fromVersionId", CatalogErrors.UnknownVersion, $"Wersja {sourceId} nie należy do tego kursu."));
            }
        }

        if (await versions.AnyInLineAsync(courseId, languageCode, EditorialWorkflow.OpenStates, ct))
        {
            return CourseVersion.OpenVersionExists(languageCode);
        }

        var now = clock.GetUtcNow();
        var versionNo = VersionNo.After(await versions.HighestVersionNoAsync(courseId, languageCode, ct));
        var version = CourseVersion.StartDraft(courseId, languageCode, versionNo, source, request.UserId, now);

        try
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(ct);

            // Kurs usunięty po odczycie: nowa wersja nie może się przemknąć (dotknięcie żywego wiersza kursu).
            if (!await courses.TouchAsync(courseId, now, ct))
            {
                return Failure.NotFound($"Kurs {request.CourseId} nie istnieje.");
            }

            versions.Add(version);
            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (Exception exception) when (persistence.IsUniqueViolation(exception, CatalogUniqueRules.CourseVersionNo))
        {
            // Równoległe utworzenie wersji w tym samym języku zajęło numer (indeks unikalny).
            return CourseVersion.OpenVersionExists(languageCode);
        }
        catch (Exception exception) when (persistence.IsConcurrencyLoss(exception))
        {
            return DraftFailures.ConcurrencyConflict();
        }

        return new CourseVersionCreated(version.Id.Value, version.VersionNo.Value, version.RowVersion);
    }
}
