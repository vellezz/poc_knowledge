using Materials.Application.Common;
using Materials.Application.Features.Tags;
using Materials.Application.Features.Tags.ListTags;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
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
        if (!QueryParameter.Optional(query.Language, "language", LanguageCode.Create).TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        if (!PageRequest<CodeKey>.Create(query.Limit, query.Cursor, PageLimit.DictionaryDefault, PageLimit.DictionaryMax).TryGetValue(out var page, out var invalidPage)) return invalidPage;
        var tags = db.Tags.AsNoTracking();
        if (language is { } wanted) tags = tags.Where(t => t.Language == wanted);
        if (page.After is { } after)
        {
            var afterCode = after.Code;
            var lastId = TagId.From(after.Id);
            tags = tags.Where(t => string.Compare((string)t.Code, afterCode) > 0
                || ((string)t.Code == afterCode && t.Id.CompareTo(lastId) > 0));
        }

        var rows = await tags.OrderBy(t => t.Code).ThenBy(t => t.Id).Take(page.Limit + 1).ToListAsync(cancellationToken);
        return new Page<DictionariesTagDto>(
            [.. rows.Take(page.Limit).Select(t => new DictionariesTagDto(t.Code.Value, t.Language.Value, t.Name))],
            page.NextCursor(rows, t => new CodeKey(t.Code.Value, t.Id.Value)));
    }
}
