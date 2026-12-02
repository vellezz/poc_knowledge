using Materials.Application.Features.ContentVersions.GetWrittenVersion;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using GetWrittenVersionQuery = Materials.Application.Features.ContentVersions.GetWrittenVersion.GetWrittenVersion;

namespace Materials.Infrastructure.Features.ContentVersions.GetWrittenVersion;

internal sealed class GetWrittenVersionHandler(MaterialsDbContext db) : IRequestHandler<GetWrittenVersionQuery, Result<WrittenVersion>>
{
    public async Task<Result<WrittenVersion>> Handle(GetWrittenVersionQuery query, CancellationToken cancellationToken)
    {
        var version = db.ContentVersions.Local.SingleOrDefault(v => v.Id == ContentVersionId.From(query.VersionId));
        if (version is null) return ContentVersionErrors.NotFound(query.VersionId);
        var isStale = await StaleCheck.IsStaleAsync(db, version.ContentId, version.SourceVersionId?.Value, cancellationToken);
        return new WrittenVersion(
            version.Id.Value, version.VersionNo.Value, EnumText.ToText(version.State), version.PublishedAt,
            Convert.ToBase64String(version.RowVersion), version.Body.Markdown, isStale);
    }
}
