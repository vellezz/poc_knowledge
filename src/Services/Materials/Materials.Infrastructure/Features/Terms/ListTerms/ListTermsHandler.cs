using Materials.Application.Features.Terms;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ListTermsQuery = Materials.Application.Features.Terms.ListTerms.ListTerms;

namespace Materials.Infrastructure.Features.Terms.ListTerms;

internal sealed class ListTermsHandler(MaterialsDbContext db) : IRequestHandler<ListTermsQuery, Result<Page<DictionariesTermDto>>>
{
    public async Task<Result<Page<DictionariesTermDto>>> Handle(ListTermsQuery query, CancellationToken cancellationToken)
    {
        if (!DictionaryPaging.Parse(query.Cursor, query.Limit).TryGetValue(out var paging, out var invalidPaging)) return invalidPaging;
        var (take, afterCode, afterId) = paging;
        var terms = db.Terms.AsNoTracking().Where(t => !t.IsDeleted);
        if (query.Language is { } language) terms = terms.Where(t => t.Language == LanguageFilter.Parse(language));
        if (afterCode is not null)
        {
            terms = terms.Where(t => string.Compare((string)(object)t.Code, afterCode) > 0
                || ((string)(object)t.Code == afterCode && ((Guid)(object)t.Id).CompareTo(afterId) > 0));
        }

        var rows = await terms.OrderBy(t => t.Code).ThenBy(t => t.Id).Take(take + 1).ToListAsync(cancellationToken);
        return DictionaryPaging.ToPage(rows, take, t => t.Code.Value, t => t.Id.Value,
            t => new DictionariesTermDto(t.Code.Value, t.Language.Value, t.Name, t.Definition, t.UpdatedAt));
    }
}
