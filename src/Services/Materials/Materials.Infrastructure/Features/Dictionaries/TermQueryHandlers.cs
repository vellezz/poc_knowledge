using Materials.Application.Features.Terms;
using Materials.Application.Features.Terms.GetTerm;
using Materials.Application.Features.Terms.ListTerms;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Dictionaries;

/// <summary>Odczyt nieusuniętych pojęć: wpis po kodzie i języku, lista stronicowana kursorem (kod, id).</summary>
internal sealed class TermQueryHandlers(MaterialsReadDbContext db)
    : IRequestHandler<GetTerm, Result<TermDto>>, IRequestHandler<ListTerms, Result<Page<TermDto>>>
{
    public async Task<Result<TermDto>> Handle(GetTerm request, CancellationToken ct)
        => await db.Terms.AsNoTracking().SingleOrDefaultAsync(t => t.Code == request.Code && t.Language == request.Language, ct) is { } term
            ? ToDto(term)
            : Domain.Terms.TermErrors.NotFound(request.Code, request.Language);

    public async Task<Result<Page<TermDto>>> Handle(ListTerms request, CancellationToken ct)
    {
        var paging = DictionaryPaging.Parse(request.Cursor, request.Limit);
        if (!paging.IsSuccess)
        {
            return paging.Failure!;
        }

        var (take, afterCode, afterId) = paging.Value;
        var query = db.Terms.AsNoTracking();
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

    private static TermDto ToDto(TermRow t) => new(t.Code, t.Language, t.Name, t.Definition, t.UpdatedAt);
}
