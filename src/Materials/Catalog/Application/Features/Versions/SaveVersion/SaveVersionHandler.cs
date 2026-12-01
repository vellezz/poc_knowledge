using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.Features.Workflow;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Workflow;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.Markup;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Versions;

/// <summary>
/// Zapis szkicu w jednej transakcji: walidacja pól, przetworzenie treści, sprawdzenie wskazanych kodów, potem
/// <see cref="ContentVersion.Revise"/> (zastąpienie pól, treści i kolekcji, przeliczenie spisów) i zapis w kolejności blokad
/// <see cref="DraftSave{TVersion, TId, TParent, TParentId}"/>. Przy błędach nic się nie zmienia. <c>UserId</c> nie jest
/// zapisywany: zapis szkicu nie jest zmianą stanu, więc nie trafia do dziennika obiegu.
/// </summary>
internal sealed class SaveVersionHandler(
    IContentRepository contents, IContentVersionRepository versions, IReferenceDirectory directory,
    ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence, TimeProvider clock)
    : IRequestHandler<SaveVersion, Result<SaveResult>>
{
    private readonly DraftSave<ContentVersion, ContentVersionId, Content, ContentId> _save = new(contents, versions, unitOfWork, persistence, clock);

    public async Task<Result<SaveResult>> Handle(SaveVersion request, CancellationToken ct)
    {
        // Odczyt wersji i żywości rodzica to osobne polecenia, nie złączenie (kolejność blokad rodzic -> wersja).
        var version = await versions.FindForRevisionAsync(ContentVersionId.From(request.VersionId), ct);
        if (version is null || !await contents.ExistsAsync(version.ContentId, ct))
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
        var revision = VersionCommandValidator.Validate(cmd, errors);
        if (errors.Any(e => e.Code == CatalogErrors.TooLarge))
        {
            // Za duże listy: bez przetwarzania treści i zapytań o kody.
            return Failure.Validation(errors);
        }

        var markup = MarkupProcessor.Process(cmd.BodyMarkdown ?? string.Empty);
        errors.AddRange(markup.Errors.Select(e => ValidationError.ForLine(e.Line, e.Code, e.Message)));
        await new ReferenceChecks(directory).CheckAsync(version.Language, cmd, markup, revision, errors, ct);
        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

        version.Revise(revision, markup);
        if (await _save.SaveAsync(version, version.ContentId, request.RowVersion, ct) is { } failure)
        {
            return failure;
        }

        var isStale = version.SourceVersionId is { } source
                      && TranslationStaleness.IsStale(source.Value, await versions.LineFactsAsync(version.ContentId, ct));
        return new SaveResult(version.RowVersion, version.Body.Markdown, isStale);
    }
}
