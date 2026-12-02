using Materials.Application.Features.ContentVersions.GetVersion;
using Materials.Domain.BuildingBlocks;
using MediatR;
using GetVersionQuery = Materials.Application.Features.ContentVersions.GetVersion.GetVersion;

namespace Materials.Infrastructure.Features.ContentVersions.GetVersion;

internal sealed class GetVersionHandler(ContentVersionReader versions) : IRequestHandler<GetVersionQuery, Result<VersionDetail>>
{
    public async Task<Result<VersionDetail>> Handle(GetVersionQuery query, CancellationToken cancellationToken)
        => await versions.FindAsync(query.VersionId, cancellationToken) is { } version
            ? version
            : Failure.NotFound($"Wersja {query.VersionId} nie istnieje.");
}
