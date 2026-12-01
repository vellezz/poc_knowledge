using Materials.Catalog.Application.Features.Dictionaries;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Shared.Domain;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Queries.Dictionaries;

/// <summary>Listy słowników experience i języków (krótkie, bez stronicowania), po kodzie.</summary>
internal sealed class DictionaryQueryHandlers(CatalogDbContext db)
    : IRequestHandler<ListExperiences, Result<ItemList<ExperienceDto>>>, IRequestHandler<ListLanguages, Result<ItemList<LanguageDto>>>
{
    public async Task<Result<ItemList<ExperienceDto>>> Handle(ListExperiences request, CancellationToken ct)
        => new ItemList<ExperienceDto>(await db.Experiences.AsNoTracking().OrderBy(e => e.Code)
            .Select(e => new ExperienceDto(e.Code, e.Name)).ToListAsync(ct));

    public async Task<Result<ItemList<LanguageDto>>> Handle(ListLanguages request, CancellationToken ct)
        => new ItemList<LanguageDto>(await db.Languages.AsNoTracking().OrderBy(l => l.Code)
            .Select(l => new LanguageDto(l.Code, l.Name, l.Collation)).ToListAsync(ct));
}
