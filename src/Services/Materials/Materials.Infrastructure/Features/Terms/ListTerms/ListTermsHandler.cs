using Materials.Application.Common;
using Materials.Application.Features.Terms;
using Materials.Application.Features.Terms.ListTerms;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Terms;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Terms.ListTerms;

internal sealed class ListTermsHandler(MaterialsDbContext db) : IRequestHandler<ListTermsQuery, Result<Page<DictionariesTermDto>>>
{
    public async Task<Result<Page<DictionariesTermDto>>> Handle(ListTermsQuery query, CancellationToken cancellationToken)
    {
        if (!QueryParameter.Optional(query.Language, "language", LanguageCode.Create).TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        if (!PageRequest<CodeKey>.Create(query.Limit, query.Cursor, PageLimit.DictionaryDefault, PageLimit.DictionaryMax).TryGetValue(out var page, out var invalidPage)) return invalidPage;
        var terms = db.Terms.AsNoTracking();
        if (language is { } wanted) terms = terms.Where(t => t.Language == wanted);
        if (page.After is { } after)
        {
            var afterCode = after.Code;
            var lastId = TermId.From(after.Id);
            terms = terms.Where(t => string.Compare((string)t.Code, afterCode) > 0
                || ((string)t.Code == afterCode && t.Id.CompareTo(lastId) > 0));
        }

        var rows = await terms.OrderBy(t => t.Code).ThenBy(t => t.Id).Take(page.Limit + 1).ToListAsync(cancellationToken);
        return new Page<DictionariesTermDto>(
            [.. rows.Take(page.Limit).Select(t => new DictionariesTermDto(t.Code.Value, t.Language.Value, t.Name, t.Definition, t.UpdatedAt))],
            page.NextCursor(rows, t => new CodeKey(t.Code.Value, t.Id.Value)));
    }
}
