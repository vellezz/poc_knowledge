using Materials.Application.Features;
using Materials.Application.Features.Languages;
using Materials.Application.Features.Languages.ListLanguages;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Languages;

/// <summary>Słownik języków (krótki, bez stronicowania), po kodzie.</summary>
internal sealed class ListLanguagesHandler(MaterialsReadDbContext db) : IRequestHandler<ListLanguages, Result<ItemList<LanguageDto>>>
{
    public async Task<Result<ItemList<LanguageDto>>> Handle(ListLanguages query, CancellationToken cancellationToken)
        => new ItemList<LanguageDto>(await db.Languages.AsNoTracking().OrderBy(l => l.Code)
            .Select(l => new LanguageDto(l.Code.Value, l.Name, l.Collation)).ToListAsync(cancellationToken));
}
