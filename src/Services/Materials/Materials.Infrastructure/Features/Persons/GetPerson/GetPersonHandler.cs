using Materials.Application.Features.Persons;
using Materials.Application.Features.Persons.GetPerson;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Markup;
using Materials.Domain.Persons;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Persons.GetPerson;

internal sealed class GetPersonHandler(MaterialsDbContext db) : IRequestHandler<GetPersonQuery, Result<DictionariesPersonDto>>
{
    public async Task<Result<DictionariesPersonDto>> Handle(GetPersonQuery query, CancellationToken cancellationToken)
    {
        if (!DictionaryCode.Create(query.Code).TryGetValue(out var code, out var invalidCode)) return invalidCode;
        if (!LanguageCode.Create(query.Language, "language").TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        var person = await db.People.AsNoTracking()
            .Where(p => p.Code == code && p.Language == language)
            .Select(p => new DictionariesPersonDto(p.Code.Value, p.Language.Value, p.Name, p.Title, p.Bio,
                p.PhotoMediaId == null ? null : ExternalId.Format(p.PhotoMediaId.Value)))
            .SingleOrDefaultAsync(cancellationToken);
        if (person is null) return PersonErrors.NotFound(code, language);
        return person;
    }
}
