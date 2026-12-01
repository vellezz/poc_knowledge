using Materials.Catalog.Application.Features.Dictionaries;
using Materials.Catalog.Domain.Markup;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Queries.Dictionaries;

/// <summary>Odczyt osób: wpis po kodzie i języku, lista stronicowana kursorem (kod, id). Zdjęcie jako base62.</summary>
internal sealed class PersonQueryHandlers(CatalogDbContext db)
    : IRequestHandler<GetPerson, Result<PersonDto>>, IRequestHandler<ListPersons, Result<Page<PersonDto>>>
{
    public async Task<Result<PersonDto>> Handle(GetPerson request, CancellationToken ct)
        => await db.People.AsNoTracking().SingleOrDefaultAsync(p => p.Code == request.Code && p.Language == request.Language, ct) is { } person
            ? ToDto(person)
            : DictionaryFailures.PersonNotFound(request.Code, request.Language);

    public async Task<Result<Page<PersonDto>>> Handle(ListPersons request, CancellationToken ct)
    {
        var paging = DictionaryPaging.Parse(request.Cursor, request.Limit);
        if (!paging.IsSuccess)
        {
            return paging.Failure!;
        }

        var (take, afterCode, afterId) = paging.Value;
        var query = db.People.AsNoTracking();
        if (request.Language is { } language)
        {
            query = query.Where(p => p.Language == language);
        }

        if (afterCode is not null)
        {
            query = query.Where(p => string.Compare(p.Code, afterCode) > 0 || (p.Code == afterCode && p.Id.CompareTo(afterId) > 0));
        }

        var rows = await query.OrderBy(p => p.Code).ThenBy(p => p.Id).Take(take + 1).ToListAsync(ct);
        return DictionaryPaging.ToPage(rows, take, p => p.Code, p => p.Id, ToDto);
    }

    private static PersonDto ToDto(Person p)
        => new(p.Code, p.Language, p.Name, p.Title, p.Bio, p.PhotoMediaId is { } id ? ExternalId.Format(id) : null);
}
