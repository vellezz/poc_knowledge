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
        => query is { Code: { } code, Language: { } language }
           && await db.People.AsNoTracking().SingleOrDefaultAsync(p => p.Code == code.Value && p.Language == language, cancellationToken) is { } person
            ? PersonRows.ToDto(person)
            : PersonErrors.NotFound(query.Code, query.Language);
}
