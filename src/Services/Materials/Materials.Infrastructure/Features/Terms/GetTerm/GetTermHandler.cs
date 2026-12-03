using Materials.Application.Features.Terms;
using Materials.Application.Features.Terms.GetTerm;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Terms;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Terms.GetTerm;

internal sealed class GetTermHandler(MaterialsDbContext db) : IRequestHandler<GetTermQuery, Result<DictionariesTermDto>>
{
    public async Task<Result<DictionariesTermDto>> Handle(GetTermQuery query, CancellationToken cancellationToken)
    {
        if (!DictionaryCode.Create(query.Code).TryGetValue(out var code, out var invalidCode)) return invalidCode;
        if (!LanguageCode.Create(query.Language, "language").TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        var term = await db.Terms.AsNoTracking()
            .Where(t => t.Code == code && t.Language == language)
            .Select(t => new DictionariesTermDto(t.Code.Value, t.Language.Value, t.Name, t.Definition, t.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);
        if (term is null) return TermErrors.NotFound(code, language);
        return term;
    }
}
