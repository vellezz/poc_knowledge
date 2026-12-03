using Materials.Application.Common;
using Materials.Application.Features.Persons;
using Materials.Application.Features.Persons.ListPersons;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Markup;
using Materials.Domain.Persons;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Persons.ListPersons;

internal sealed class ListPersonsHandler(MaterialsDbContext db) : IRequestHandler<ListPersonsQuery, Result<Page<DictionariesPersonDto>>>
{
    public async Task<Result<Page<DictionariesPersonDto>>> Handle(ListPersonsQuery query, CancellationToken cancellationToken)
    {
        if (!QueryParameter.Optional(query.Language, "language", LanguageCode.Create).TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        if (!PageRequest<CodeKey>.Create(query.Limit, query.Cursor, PageLimit.DictionaryDefault, PageLimit.DictionaryMax).TryGetValue(out var page, out var invalidPage)) return invalidPage;
        var people = db.People.AsNoTracking();
        if (language is { } wanted) people = people.Where(p => p.Language == wanted);
        if (page.After is { } after)
        {
            var afterCode = after.Code;
            var lastId = PersonId.From(after.Id);
            people = people.Where(p => string.Compare((string)p.Code, afterCode) > 0
                || ((string)p.Code == afterCode && p.Id.CompareTo(lastId) > 0));
        }

        var rows = await people.OrderBy(p => p.Code).ThenBy(p => p.Id).Take(page.Limit + 1).ToListAsync(cancellationToken);
        return new Page<DictionariesPersonDto>(
            [.. rows.Take(page.Limit).Select(p => new DictionariesPersonDto(
                p.Code.Value, p.Language.Value, p.Name, p.Title, p.Bio, p.PhotoMediaId is { } photo ? ExternalId.Format(photo) : null))],
            page.NextCursor(rows, p => new CodeKey(p.Code.Value, p.Id.Value)));
    }
}
