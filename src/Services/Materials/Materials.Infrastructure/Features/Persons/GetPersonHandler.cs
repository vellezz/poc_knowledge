using Materials.Application.Features.Persons;
using Materials.Application.Features.Persons.GetPerson;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Markup;
using Materials.Domain.Persons;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Persons;

internal sealed class GetPersonHandler(MaterialsDbContext db) : IRequestHandler<GetPerson, Result<PersonDto>>
{
    public async Task<Result<PersonDto>> Handle(GetPerson query, CancellationToken cancellationToken)
        => query is { Code: { } code, Language: { } language }
           && await db.People.AsNoTracking()
               .Where(p => p.Code == code && p.Language == language)
               .Select(p => new PersonDto(p.Code.Value, p.Language.Value, p.Name, p.Title, p.Bio,
                   p.PhotoMediaId == null ? null : ExternalId.Format(p.PhotoMediaId.Value)))
               .SingleOrDefaultAsync(cancellationToken) is { } person
            ? person
            : PersonErrors.NotFound(query.Code, query.Language);
}
