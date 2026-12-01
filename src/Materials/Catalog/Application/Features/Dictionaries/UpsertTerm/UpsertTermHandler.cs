using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Terms;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

/// <summary><c>PUT</c> pojęcia; na usuniętym pojęciu przywraca ten sam wiersz (wynik jak przy utworzeniu).</summary>
internal sealed class UpsertTermHandler(
    ITermRepository terms, IReferenceDirectory directory, ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence, TimeProvider clock)
    : IRequestHandler<UpsertTerm, Result<Upserted<TermDto>>>
{
    public async Task<Result<Upserted<TermDto>>> Handle(UpsertTerm request, CancellationToken ct)
    {
        var input = request.Input;
        var errors = new List<ValidationError>();
        var key = await DictionaryKeys.ValidateAsync(directory, request.Code, request.Language, errors, ct);
        FieldRules.RequiredText(errors, "name", input.Name, Term.NameMaxLength);
        FieldRules.RequiredText(errors, "definition", input.Definition);
        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

        var (code, language) = key!.Value;

        // Indeks unikalny obejmuje też usunięte pojęcia, więc usunięte jest przywracane, a nie wstawiane obok.
        return await DictionaryUpsert.WithRetryAsync<Upserted<TermDto>>(unitOfWork, persistence, async () =>
        {
            var term = await terms.FindIncludingDeletedAsync(code.Value, language.Value, ct);
            var created = term is null || term.IsDeleted;
            if (term is null)
            {
                term = Term.Create(code, language, input.Name!, input.Definition!, clock.GetUtcNow());
                terms.Add(term);
            }
            else
            {
                term.Revise(input.Name!, input.Definition!, clock.GetUtcNow());
            }

            return () => new Upserted<TermDto>(new TermDto(term.Code.Value, term.Language.Value, term.Name, term.Definition, term.UpdatedAt), created);
        }, ct);
    }
}
