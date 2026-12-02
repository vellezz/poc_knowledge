using Materials.Application.Features.Persons;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Markup;
using Materials.Domain.Persons;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using GetPersonQuery = Materials.Application.Features.Persons.GetPerson.GetPerson;

namespace Materials.Infrastructure.Features.Persons.GetPerson;

internal sealed class GetPersonHandler(MaterialsDbContext db) : IRequestHandler<GetPersonQuery, Result<DictionariesPersonDto>>
{
    public async Task<Result<DictionariesPersonDto>> Handle(GetPersonQuery query, CancellationToken cancellationToken)
        => query is { Code: { } code, Language: { } language }
           && await db.People.AsNoTracking()
               .Where(p => p.Code == code && p.Language == language)
               .Select(p => new DictionariesPersonDto(p.Code.Value, p.Language.Value, p.Name, p.Title, p.Bio,
                   p.PhotoMediaId == null ? null : ExternalId.Format(p.PhotoMediaId.Value)))
               .SingleOrDefaultAsync(cancellationToken) is { } person
            ? person
            : PersonErrors.NotFound(query.Code, query.Language);
}
