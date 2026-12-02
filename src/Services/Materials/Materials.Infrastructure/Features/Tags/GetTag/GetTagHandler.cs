using Materials.Application.Features.Tags;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Tags;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using GetTagQuery = Materials.Application.Features.Tags.GetTag.GetTag;

namespace Materials.Infrastructure.Features.Tags.GetTag;

internal sealed class GetTagHandler(MaterialsDbContext db) : IRequestHandler<GetTagQuery, Result<DictionariesTagDto>>
{
    public async Task<Result<DictionariesTagDto>> Handle(GetTagQuery query, CancellationToken cancellationToken)
        => query is { Code: { } code, Language: { } language }
           && await db.Tags.AsNoTracking()
               .Where(t => t.Code == code && t.Language == language)
               .Select(t => new DictionariesTagDto(t.Code.Value, t.Language.Value, t.Name))
               .SingleOrDefaultAsync(cancellationToken) is { } tag
            ? tag
            : TagErrors.NotFound(query.Code, query.Language);
}
