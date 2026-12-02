using Materials.Application.Features.Terms;
using Materials.Application.Features.Terms.ListTerms;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Terms;

/// <summary>Nieusunięte pojęcia (opcjonalnie jednego języka) stronicowane kursorem (kod, id).</summary>
internal sealed class ListTermsHandler(MaterialsReadDbContext db) : IRequestHandler<ListTerms, Result<Page<TermDto>>>
{
    public async Task<Result<Page<TermDto>>> Handle(ListTerms query, CancellationToken cancellationToken)
    {
        if (!DictionaryPaging.Parse(query.Cursor, query.Limit).TryGetValue(out var paging, out var invalidPaging)) return invalidPaging;
        var (take, afterCode, afterId) = paging;
        var terms = db.Terms.AsNoTracking();
        if (query.Language is { } language) terms = terms.Where(t => t.Language == LanguageFilter.Parse(language));
        if (afterCode is not null) terms = terms.Where(t => string.Compare(t.Code, afterCode) > 0 || (t.Code == afterCode && t.Id.CompareTo(afterId) > 0));
        var rows = await terms.OrderBy(t => t.Code).ThenBy(t => t.Id).Take(take + 1).ToListAsync(cancellationToken);
        return DictionaryPaging.ToPage(rows, take, t => t.Code, t => t.Id, t => new TermDto(t.Code, t.Language.Value, t.Name, t.Definition, t.UpdatedAt));
    }
}
