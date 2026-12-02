using Materials.Application.Features.Terms;
using Materials.Application.Features.Terms.GetTerm;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Terms;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Terms;

/// <summary>Nieusunięte pojęcie po kodzie i języku.</summary>
internal sealed class GetTermHandler(MaterialsReadDbContext db) : IRequestHandler<GetTerm, Result<TermDto>>
{
    public async Task<Result<TermDto>> Handle(GetTerm query, CancellationToken cancellationToken)
        => await db.Terms.AsNoTracking()
               .Where(t => t.Code == query.Code && t.Language == query.Language)
               .Select(t => new TermDto(t.Code, t.Language, t.Name, t.Definition, t.UpdatedAt))
               .SingleOrDefaultAsync(cancellationToken) is { } term
            ? term
            : TermErrors.NotFound(query.Code, query.Language);
}
