using Materials.Application.Features;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.FindWhereUsed;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading.FindWhereUsed;

internal sealed class FindWhereUsedHandler(MaterialsDbContext db) : IRequestHandler<FindWhereUsedQuery, Result<ItemList<WhereUsedItem>>>
{
    public async Task<Result<ItemList<WhereUsedItem>>> Handle(FindWhereUsedQuery query, CancellationToken cancellationToken)
    {
        if (!ReferenceTarget.Parse(query.Kind, query.Code, allowMedia: true).TryGetValue(out var target, out var invalidTarget)) return invalidTarget;
        var versions =
            from v in db.ContentVersions.AsNoTracking()
            join c in db.Contents on v.ContentId equals c.Id
            select new { Version = v, c.Slug };

        if (target.Kind is null)
        {
            var mediaId = target.ExternalId!.Value;
            var media = await versions
                .Where(x => x.Version.Media.Any(m => m.MediaId == mediaId))
                .Select(x => new { x.Version.ContentId, x.Slug, VersionId = x.Version.Id, x.Version.Language, x.Version.VersionNo, x.Version.State })
                .ToListAsync(cancellationToken);
            return new ItemList<WhereUsedItem>([.. media
                .OrderBy(r => r.Slug.Value, StringComparer.Ordinal).ThenBy(r => r.Language.Value, StringComparer.Ordinal).ThenBy(r => r.VersionNo.Value)
                .Select(r => new WhereUsedItem(r.ContentId.Value, r.Slug.Value, r.VersionId.Value, r.Language.Value, EnumText.ToText(r.State), EnumText.ToText(ReferencePlacement.Body)))]);
        }

        var matches = target.Matches();
        var references = await versions
            .SelectMany(x => x.Version.References.AsQueryable().Where(matches), (x, r) => new
            {
                x.Version.ContentId, x.Slug, VersionId = x.Version.Id, x.Version.Language, x.Version.VersionNo, x.Version.State, r.Placement,
            })
            .Distinct()
            .ToListAsync(cancellationToken);
        return new ItemList<WhereUsedItem>([.. references
            .OrderBy(r => r.Slug.Value, StringComparer.Ordinal).ThenBy(r => r.Language.Value, StringComparer.Ordinal).ThenBy(r => r.VersionNo.Value).ThenBy(r => r.Placement)
            .Select(r => new WhereUsedItem(r.ContentId.Value, r.Slug.Value, r.VersionId.Value, r.Language.Value, EnumText.ToText(r.State), EnumText.ToText(r.Placement)))]);
    }
}
