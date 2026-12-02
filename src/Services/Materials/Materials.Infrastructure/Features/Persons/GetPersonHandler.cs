using Materials.Application.Features.Persons;
using Materials.Application.Features.Persons.GetPerson;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Persons;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Persons;

/// <summary>Osoba po kodzie i języku; zdjęcie jako base62.</summary>
internal sealed class GetPersonHandler(MaterialsReadDbContext db) : IRequestHandler<GetPerson, Result<PersonDto>>
{
    public async Task<Result<PersonDto>> Handle(GetPerson query, CancellationToken cancellationToken)
        => await db.People.AsNoTracking().SingleOrDefaultAsync(p => p.Code == query.Code && p.Language == query.Language, cancellationToken) is { } person
            ? PersonRows.ToDto(person)
            : PersonErrors.NotFound(query.Code, query.Language);
}
