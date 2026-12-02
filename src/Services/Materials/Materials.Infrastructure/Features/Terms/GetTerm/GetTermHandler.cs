using Materials.Application.Features.Terms;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Terms;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using GetTermQuery = Materials.Application.Features.Terms.GetTerm.GetTerm;

namespace Materials.Infrastructure.Features.Terms.GetTerm;

internal sealed class GetTermHandler(MaterialsDbContext db) : IRequestHandler<GetTermQuery, Result<DictionariesTermDto>>
{
    public async Task<Result<DictionariesTermDto>> Handle(GetTermQuery query, CancellationToken cancellationToken)
        => query is { Code: { } code, Language: { } language }
           && await db.Terms.AsNoTracking()
               .Where(t => !t.IsDeleted && t.Code == code && t.Language == language)
               .Select(t => new DictionariesTermDto(t.Code.Value, t.Language.Value, t.Name, t.Definition, t.UpdatedAt))
               .SingleOrDefaultAsync(cancellationToken) is { } term
            ? term
            : TermErrors.NotFound(query.Code, query.Language);
}
