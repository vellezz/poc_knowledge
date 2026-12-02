using Materials.Application.Features.Terms;
using Materials.Application.Features.Terms.GetTerm;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Terms;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Terms;

internal sealed class GetTermHandler(MaterialsDbContext db) : IRequestHandler<GetTerm, Result<TermDto>>
{
    public async Task<Result<TermDto>> Handle(GetTerm query, CancellationToken cancellationToken)
        => query is { Code: { } code, Language: { } language }
           && await db.Terms.AsNoTracking()
               .Where(t => !t.IsDeleted && t.Code == code && t.Language == language)
               .Select(t => new TermDto(t.Code.Value, t.Language.Value, t.Name, t.Definition, t.UpdatedAt))
               .SingleOrDefaultAsync(cancellationToken) is { } term
            ? term
            : TermErrors.NotFound(query.Code, query.Language);
}
