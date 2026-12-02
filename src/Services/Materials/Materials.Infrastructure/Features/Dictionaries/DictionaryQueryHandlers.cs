using Materials.Application.Features;
using Materials.Application.Features.Experiences;
using Materials.Application.Features.Experiences.ListExperiences;
using Materials.Application.Features.Languages;
using Materials.Application.Features.Languages.ListLanguages;
using Materials.Infrastructure.Persistence.Read;
using Materials.Domain.BuildingBlocks;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Dictionaries;

/// <summary>Listy słowników experience i języków (krótkie, bez stronicowania), po kodzie.</summary>
internal sealed class DictionaryQueryHandlers(MaterialsReadDbContext db)
    : IRequestHandler<ListExperiences, Result<ItemList<ExperienceDto>>>, IRequestHandler<ListLanguages, Result<ItemList<LanguageDto>>>
{
    public async Task<Result<ItemList<ExperienceDto>>> Handle(ListExperiences request, CancellationToken ct)
        => new ItemList<ExperienceDto>(await db.Experiences.AsNoTracking().OrderBy(e => e.Code)
            .Select(e => new ExperienceDto(e.Code, e.Name)).ToListAsync(ct));

    public async Task<Result<ItemList<LanguageDto>>> Handle(ListLanguages request, CancellationToken ct)
        => new ItemList<LanguageDto>(await db.Languages.AsNoTracking().OrderBy(l => l.Code)
            .Select(l => new LanguageDto(l.Code, l.Name, l.Collation)).ToListAsync(ct));
}
