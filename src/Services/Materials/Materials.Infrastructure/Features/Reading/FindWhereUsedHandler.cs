using Materials.Application.Features.Reading.FindWhereUsed;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>
/// Zapytanie w drugą stronę dla panelu: wszystkie wersje (dowolny stan, język, experience) nieusuniętych materiałów, które
/// wskazują kod — ze spisu odwołań albo, dla mediów, ze spisu mediów; po slugu, języku, numerze wersji i miejscu.
/// </summary>
internal sealed class FindWhereUsedHandler(MaterialsReadDbContext db) : IRequestHandler<FindWhereUsed, Result<IReadOnlyList<WhereUsedItem>>>
{
    public async Task<Result<IReadOnlyList<WhereUsedItem>>> Handle(FindWhereUsed query, CancellationToken cancellationToken)
    {
        if (!ReferenceTarget.Parse(query.Kind, query.Code, allowMedia: true).TryGetValue(out var target, out var invalidTarget)) return invalidTarget;
        if (target.Kind is null)
        {
            var mediaId = target.ExternalId!.Value;
            var media = await (
                    from m in db.ContentVersionMedia
                    where m.MediaId == mediaId
                    join v in db.ContentVersions on m.VersionId equals v.Id
                    join c in db.Contents on v.ContentId equals c.Id
                    select new { v.ContentId, c.Slug, m.VersionId, v.Language, v.VersionNo, v.State })
                .Distinct()
                .ToListAsync(cancellationToken);
            return media
                .OrderBy(r => r.Slug, StringComparer.Ordinal).ThenBy(r => r.Language.Value, StringComparer.Ordinal).ThenBy(r => r.VersionNo)
                .Select(r => new WhereUsedItem(r.ContentId, r.Slug, r.VersionId, r.Language.Value, EnumText.ToText(r.State), EnumText.ToText(ReferencePlacement.Body)))
                .ToList();
        }

        var references = await (
                from r in db.ContentVersionReferences.Where(target.Matches())
                join v in db.ContentVersions on r.VersionId equals v.Id
                join c in db.Contents on v.ContentId equals c.Id
                select new { v.ContentId, c.Slug, r.VersionId, v.Language, v.VersionNo, v.State, r.Placement })
            .Distinct()
            .ToListAsync(cancellationToken);
        return references
            .OrderBy(r => r.Slug, StringComparer.Ordinal).ThenBy(r => r.Language.Value, StringComparer.Ordinal).ThenBy(r => r.VersionNo).ThenBy(r => r.Placement)
            .Select(r => new WhereUsedItem(r.ContentId, r.Slug, r.VersionId, r.Language.Value, EnumText.ToText(r.State), EnumText.ToText(r.Placement)))
            .ToList();
    }
}
