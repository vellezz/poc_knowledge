using Materials.Application.Features.Tags;
using Materials.Application.Features.Tags.GetTag;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Tags;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Tags.GetTag;

internal sealed class GetTagHandler(MaterialsDbContext db) : IRequestHandler<GetTagQuery, Result<DictionariesTagDto>>
{
    public async Task<Result<DictionariesTagDto>> Handle(GetTagQuery query, CancellationToken cancellationToken)
    {
        if (!DictionaryCode.Create(query.Code).TryGetValue(out var code, out var invalidCode)) return invalidCode;
        if (!LanguageCode.Create(query.Language, "language").TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        var tag = await db.Tags.AsNoTracking()
            .Where(t => t.Code == code && t.Language == language)
            .Select(t => new DictionariesTagDto(t.Code.Value, t.Language.Value, t.Name))
            .SingleOrDefaultAsync(cancellationToken);
        if (tag is null) return TagErrors.NotFound(code, language);
        return tag;
    }
}
