using Materials.Application.Features.Tags;
using Materials.Application.Features.Tags.ListTags;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Tags;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Tags.ListTags;

internal sealed class ListTagsHandler(MaterialsDbContext db) : IRequestHandler<ListTagsQuery, Result<Page<DictionariesTagDto>>>
{
    public async Task<Result<Page<DictionariesTagDto>>> Handle(ListTagsQuery query, CancellationToken cancellationToken)
    {
        if (!DictionaryPaging.Parse(query.Cursor, query.Limit).TryGetValue(out var paging, out var invalidPaging)) return invalidPaging;
        var (take, afterCode, afterId) = paging;
        var tags = db.Tags.AsNoTracking();
        if (query.Language is { } language) tags = tags.Where(t => t.Language == LanguageFilter.Parse(language));
        if (afterCode is not null)
        {
            var lastId = TagId.From(afterId);
            tags = tags.Where(t => string.Compare((string)t.Code, afterCode) > 0
                || ((string)t.Code == afterCode && t.Id.CompareTo(lastId) > 0));
        }

        var rows = await tags.OrderBy(t => t.Code).ThenBy(t => t.Id).Take(take + 1).ToListAsync(cancellationToken);
        return DictionaryPaging.ToPage(rows, take, t => t.Code.Value, t => t.Id.Value, t => new DictionariesTagDto(t.Code.Value, t.Language.Value, t.Name));
    }
}
