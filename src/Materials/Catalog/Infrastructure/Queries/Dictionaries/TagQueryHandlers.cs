using Materials.Catalog.Application.Features.Dictionaries;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Queries.Dictionaries;

/// <summary>Odczyt tagów: wpis po kodzie i języku, lista stronicowana kursorem (kod, id).</summary>
internal sealed class TagQueryHandlers(CatalogDbContext db)
    : IRequestHandler<GetTag, Result<TagDto>>, IRequestHandler<ListTags, Result<Page<TagDto>>>
{
    public async Task<Result<TagDto>> Handle(GetTag request, CancellationToken ct)
        => await db.Tags.AsNoTracking().SingleOrDefaultAsync(t => t.Code == request.Code && t.Language == request.Language, ct) is { } tag
            ? ToDto(tag)
            : DictionaryFailures.TagNotFound(request.Code, request.Language);

    public async Task<Result<Page<TagDto>>> Handle(ListTags request, CancellationToken ct)
    {
        var paging = DictionaryPaging.Parse(request.Cursor, request.Limit);
        if (!paging.IsSuccess)
        {
            return paging.Failure!;
        }

        var (take, afterCode, afterId) = paging.Value;
        var query = db.Tags.AsNoTracking();
        if (request.Language is { } language)
        {
            query = query.Where(t => t.Language == language);
        }

        if (afterCode is not null)
        {
            query = query.Where(t => string.Compare(t.Code, afterCode) > 0 || (t.Code == afterCode && t.Id.CompareTo(afterId) > 0));
        }

        var rows = await query.OrderBy(t => t.Code).ThenBy(t => t.Id).Take(take + 1).ToListAsync(ct);
        return DictionaryPaging.ToPage(rows, take, t => t.Code, t => t.Id, ToDto);
    }

    private static TagDto ToDto(Tag tag) => new(tag.Code, tag.Language, tag.Name);
}
