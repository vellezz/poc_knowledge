using Materials.Application.Features.Persons;
using Materials.Application.Features.Persons.ListPersons;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Persons;

/// <summary>Osoby (opcjonalnie jednego języka) stronicowane kursorem (kod, id).</summary>
internal sealed class ListPersonsHandler(MaterialsReadDbContext db) : IRequestHandler<ListPersons, Result<Page<PersonDto>>>
{
    public async Task<Result<Page<PersonDto>>> Handle(ListPersons query, CancellationToken cancellationToken)
    {
        if (!DictionaryPaging.Parse(query.Cursor, query.Limit).TryGetValue(out var paging, out var invalidPaging)) return invalidPaging;
        var (take, afterCode, afterId) = paging;
        var people = db.People.AsNoTracking();
        if (query.Language is { } language) people = people.Where(p => p.Language == LanguageFilter.Parse(language));
        if (afterCode is not null) people = people.Where(p => string.Compare(p.Code, afterCode) > 0 || (p.Code == afterCode && p.Id.CompareTo(afterId) > 0));
        var rows = await people.OrderBy(p => p.Code).ThenBy(p => p.Id).Take(take + 1).ToListAsync(cancellationToken);
        return DictionaryPaging.ToPage(rows, take, p => p.Code, p => p.Id, PersonRows.ToDto);
    }
}
