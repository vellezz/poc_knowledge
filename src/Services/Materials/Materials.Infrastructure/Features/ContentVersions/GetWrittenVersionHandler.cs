using Materials.Application.Features.ContentVersions.GetWrittenVersion;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Write;
using MediatR;

namespace Materials.Infrastructure.Features.ContentVersions;

internal sealed class GetWrittenVersionHandler(MaterialsWriteDbContext written, MaterialsReadDbContext read)
    : IRequestHandler<GetWrittenVersion, Result<WrittenVersion>>
{
    public async Task<Result<WrittenVersion>> Handle(GetWrittenVersion query, CancellationToken cancellationToken)
    {
        var version = written.ContentVersions.Local.SingleOrDefault(v => v.Id == ContentVersionId.From(query.VersionId));
        if (version is null) return ContentVersionErrors.NotFound(query.VersionId);
        var isStale = await StaleCheck.IsStaleAsync(read, version.ContentId.Value, version.SourceVersionId?.Value, cancellationToken);
        return new WrittenVersion(
            version.Id.Value, version.VersionNo.Value, EnumText.ToText(version.State), version.PublishedAt,
            Convert.ToBase64String(version.RowVersion), version.Body.Markdown, isStale);
    }
}
