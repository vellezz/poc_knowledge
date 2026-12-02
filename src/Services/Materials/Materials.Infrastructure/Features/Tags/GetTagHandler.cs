using Materials.Application.Features.Tags;
using Materials.Application.Features.Tags.GetTag;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Tags;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Tags;

/// <summary>Tag po kodzie i języku.</summary>
internal sealed class GetTagHandler(MaterialsReadDbContext db) : IRequestHandler<GetTag, Result<TagDto>>
{
    public async Task<Result<TagDto>> Handle(GetTag query, CancellationToken cancellationToken)
        => query is { Code: { } code, Language: { } language }
           && await db.Tags.AsNoTracking()
               .Where(t => t.Code == code.Value && t.Language == language)
               .Select(t => new TagDto(t.Code, t.Language.Value, t.Name))
               .SingleOrDefaultAsync(cancellationToken) is { } tag
            ? tag
            : TagErrors.NotFound(query.Code, query.Language);
}
