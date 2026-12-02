using Materials.Application.Features.Contents.GetContent;
using Materials.Application.Features.Contents;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using GetContentQuery = Materials.Application.Features.Contents.GetContent.GetContent;

namespace Materials.Infrastructure.Features.Contents.GetContent;

internal sealed class GetContentHandler(MaterialsDbContext db) : IRequestHandler<GetContentQuery, Result<ContentsContentDetail>>
{
    public async Task<Result<ContentsContentDetail>> Handle(GetContentQuery query, CancellationToken cancellationToken)
    {
        var contentId = ContentId.From(query.ContentId);
        var content = await db.Contents.AsNoTracking()
            .Where(c => c.Id == contentId && !c.IsDeleted)
            .Select(c => new { c.Slug, c.Type, c.CreatedAt, c.UpdatedAt })
            .SingleOrDefaultAsync(cancellationToken);
        if (content is null) return Failure.NotFound($"Materiał {query.ContentId} nie istnieje.");

        var versions = await db.ContentVersions.AsNoTracking()
            .Where(v => v.ContentId == contentId)
            .OrderBy(v => v.Language).ThenByDescending(v => v.VersionNo)
            .Select(v => new { v.Id, v.Language, v.VersionNo, v.State, v.Title, v.IsMajorChange, v.PublishedAt, v.ReviewDueAt, v.SourceVersionId })
            .ToListAsync(cancellationToken);
        var facts = versions.Select(v => new VersionFacts(v.Id.Value, v.Language, v.VersionNo.Value, v.State, v.IsMajorChange)).ToList();
        return new ContentsContentDetail(
            query.ContentId, content.Slug.Value, EnumText.ToText(content.Type), content.CreatedAt, content.UpdatedAt,
            [.. versions.Select(v => new ContentVersionSummary(
                v.Id.Value, v.Language.Value, v.VersionNo.Value, EnumText.ToText(v.State), v.Title, v.IsMajorChange, v.PublishedAt, v.ReviewDueAt,
                v.SourceVersionId?.Value, StaleCheck.IsStale(v.SourceVersionId?.Value, facts)))]);
    }
}
