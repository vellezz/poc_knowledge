using Materials.Application.Features.Contents;
using Materials.Application.Features.Contents.GetContent;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Contents;

/// <summary>Materiał w panelu z listą wersji (od języka, potem od najnowszej) i nieaktualnością tłumaczeń.</summary>
internal sealed class GetContentHandler(MaterialsReadDbContext db) : IRequestHandler<GetContent, Result<ContentDetail>>
{
    public async Task<Result<ContentDetail>> Handle(GetContent query, CancellationToken cancellationToken)
    {
        var content = await db.Contents.AsNoTracking().SingleOrDefaultAsync(c => c.Id == query.ContentId, cancellationToken);
        if (content is null) return Failure.NotFound($"Materiał {query.ContentId} nie istnieje.");
        var versions = await db.ContentVersions.AsNoTracking()
            .Where(v => v.ContentId == query.ContentId)
            .OrderBy(v => v.Language).ThenByDescending(v => v.VersionNo)
            .ToListAsync(cancellationToken);
        var facts = versions.Select(v => new VersionFacts(v.Id, v.Language, v.VersionNo, v.State, v.IsMajorChange)).ToList();
        return new ContentDetail(
            content.Id, content.Slug, EnumText.ToText(content.Type), content.CreatedAt, content.UpdatedAt,
            [.. versions.Select(v => new ContentVersionSummary(
                v.Id, v.Language.Value, v.VersionNo, EnumText.ToText(v.State), v.Title, v.IsMajorChange, v.PublishedAt, v.ReviewDueAt,
                v.SourceVersionId, StaleCheck.IsStale(v.SourceVersionId, facts)))]);
    }
}
