using Materials.Application.Features.Tags;
using Materials.Application.Features.Tags.ListTags;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Tags;

internal sealed class ListTagsHandler(MaterialsReadDbContext db) : IRequestHandler<ListTags, Result<Page<DictionariesTagDto>>>
{
    public async Task<Result<Page<DictionariesTagDto>>> Handle(ListTags query, CancellationToken cancellationToken)
    {
        if (!DictionaryPaging.Parse(query.Cursor, query.Limit).TryGetValue(out var paging, out var invalidPaging)) return invalidPaging;
        var (take, afterCode, afterId) = paging;
        var tags = db.Tags.AsNoTracking();
        if (query.Language is { } language) tags = tags.Where(t => t.Language == LanguageFilter.Parse(language));
        if (afterCode is not null) tags = tags.Where(t => string.Compare(t.Code, afterCode) > 0 || (t.Code == afterCode && t.Id.CompareTo(afterId) > 0));
        var rows = await tags.OrderBy(t => t.Code).ThenBy(t => t.Id).Take(take + 1).ToListAsync(cancellationToken);
        return DictionaryPaging.ToPage(rows, take, t => t.Code, t => t.Id, t => new DictionariesTagDto(t.Code, t.Language.Value, t.Name));
    }
}
