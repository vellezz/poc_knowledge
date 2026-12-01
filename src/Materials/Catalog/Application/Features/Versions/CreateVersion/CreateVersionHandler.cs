using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Versions;

/// <summary>
/// Nowy szkic w linii języka: <c>VersionNo</c> o jeden większy od najwyższego w tym języku, z wersji źródłowej kopia
/// albo tłumaczenie (<see cref="ContentVersion.StartDraft"/>). W linii może być najwyżej jedna otwarta wersja; wyścig
/// dwóch utworzeń rozstrzyga indeks unikalny numeru wersji.
/// </summary>
internal sealed class CreateVersionHandler(
    IContentRepository contents, IContentVersionRepository versions, IReferenceDirectory directory,
    ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence, TimeProvider clock)
    : IRequestHandler<CreateVersion, Result<VersionCreated>>
{
    public async Task<Result<VersionCreated>> Handle(CreateVersion request, CancellationToken ct)
    {
        var contentId = ContentId.From(request.ContentId);
        if (!await contents.ExistsAsync(contentId, ct))
        {
            return Failure.NotFound($"Materiał {request.ContentId} nie istnieje.");
        }

        var language = string.IsNullOrWhiteSpace(request.Language) ? null : await directory.FindLanguageAsync(request.Language, ct);
        if (language is not { } languageCode)
        {
            return Failure.Validation(ValidationError.ForField("language", CatalogErrors.UnknownLanguage, $"Język '{request.Language}' nie istnieje w słowniku."));
        }

        ContentVersion? source = null;
        if (request.FromVersionId is { } sourceId)
        {
            source = await versions.FindAsync(ContentVersionId.From(sourceId), ct);
            if (source is null || source.ContentId != contentId)
            {
                return Failure.Validation(ValidationError.ForField("fromVersionId", CatalogErrors.UnknownVersion, $"Wersja {sourceId} nie należy do tego materiału."));
            }
        }

        if (await versions.AnyInLineAsync(contentId, languageCode, EditorialWorkflow.OpenStates, ct))
        {
            return ContentVersion.OpenVersionExists(languageCode);
        }

        var now = clock.GetUtcNow();
        var versionNo = VersionNo.After(await versions.HighestVersionNoAsync(contentId, languageCode, ct));
        var version = ContentVersion.StartDraft(contentId, languageCode, versionNo, source, request.UserId, now);

        try
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(ct);

            // Materiał usunięty po odczycie: nowa wersja nie może się przemknąć (dotknięcie żywego wiersza materiału).
            if (!await contents.TouchAsync(contentId, now, ct))
            {
                return Failure.NotFound($"Materiał {request.ContentId} nie istnieje.");
            }

            versions.Add(version);
            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (Exception exception) when (persistence.IsUniqueViolation(exception, CatalogUniqueRules.ContentVersionNo))
        {
            // Równoległe utworzenie wersji w tym samym języku zajęło numer (indeks unikalny).
            return ContentVersion.OpenVersionExists(languageCode);
        }
        catch (Exception exception) when (persistence.IsConcurrencyLoss(exception))
        {
            return DraftFailures.ConcurrencyConflict();
        }

        return new VersionCreated(version.Id.Value, version.VersionNo.Value, version.RowVersion);
    }
}
