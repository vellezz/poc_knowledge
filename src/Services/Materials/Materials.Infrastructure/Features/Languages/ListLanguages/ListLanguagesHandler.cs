using Materials.Application.Features;
using Materials.Application.Features.Languages;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ListLanguagesQuery = Materials.Application.Features.Languages.ListLanguages.ListLanguages;

namespace Materials.Infrastructure.Features.Languages.ListLanguages;

internal sealed class ListLanguagesHandler(MaterialsDbContext db) : IRequestHandler<ListLanguagesQuery, Result<ItemList<LanguageDto>>>
{
    public async Task<Result<ItemList<LanguageDto>>> Handle(ListLanguagesQuery query, CancellationToken cancellationToken)
        => new ItemList<LanguageDto>(await db.Languages.AsNoTracking().OrderBy(l => l.Code)
            .Select(l => new LanguageDto(l.Code.Value, l.Name, l.Collation.Value)).ToListAsync(cancellationToken));
}
