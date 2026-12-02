using Materials.Application.Features;
using Materials.Application.Features.Experiences;
using Materials.Application.Features.Experiences.ListExperiences;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Experiences;

/// <summary>Słownik experience (krótki, bez stronicowania), po kodzie.</summary>
internal sealed class ListExperiencesHandler(MaterialsReadDbContext db) : IRequestHandler<ListExperiences, Result<ItemList<ExperienceDto>>>
{
    public async Task<Result<ItemList<ExperienceDto>>> Handle(ListExperiences query, CancellationToken cancellationToken)
        => new ItemList<ExperienceDto>(await db.Experiences.AsNoTracking().OrderBy(e => e.Code)
            .Select(e => new ExperienceDto(e.Code.Value, e.Name)).ToListAsync(cancellationToken));
}
