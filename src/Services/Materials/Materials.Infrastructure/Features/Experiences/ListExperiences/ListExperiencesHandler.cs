using Materials.Application.Features;
using Materials.Application.Features.Experiences;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ListExperiencesQuery = Materials.Application.Features.Experiences.ListExperiences.ListExperiences;

namespace Materials.Infrastructure.Features.Experiences.ListExperiences;

internal sealed class ListExperiencesHandler(MaterialsDbContext db) : IRequestHandler<ListExperiencesQuery, Result<ItemList<ExperienceDto>>>
{
    public async Task<Result<ItemList<ExperienceDto>>> Handle(ListExperiencesQuery query, CancellationToken cancellationToken)
        => new ItemList<ExperienceDto>(await db.Experiences.AsNoTracking().OrderBy(e => e.Code)
            .Select(e => new ExperienceDto(e.Code.Value, e.Name)).ToListAsync(cancellationToken));
}
