using Materials.Application.Features.Terms;
using Materials.Application.Features.Terms.GetTerm;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Terms;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Terms;

internal sealed class GetTermHandler(MaterialsReadDbContext db) : IRequestHandler<GetTerm, Result<DictionariesTermDto>>
{
    public async Task<Result<DictionariesTermDto>> Handle(GetTerm query, CancellationToken cancellationToken)
        => query is { Code: { } code, Language: { } language }
           && await db.Terms.AsNoTracking()
               .Where(t => t.Code == code.Value && t.Language == language)
               .Select(t => new DictionariesTermDto(t.Code, t.Language.Value, t.Name, t.Definition, t.UpdatedAt))
               .SingleOrDefaultAsync(cancellationToken) is { } term
            ? term
            : TermErrors.NotFound(query.Code, query.Language);
}
