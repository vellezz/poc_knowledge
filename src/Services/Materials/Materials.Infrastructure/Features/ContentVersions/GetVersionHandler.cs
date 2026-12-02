using Materials.Application.Features.ContentVersions.GetVersion;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Infrastructure.Features.ContentVersions;

internal sealed class GetVersionHandler(ContentVersionReader versions) : IRequestHandler<GetVersion, Result<VersionDetail>>
{
    public async Task<Result<VersionDetail>> Handle(GetVersion query, CancellationToken cancellationToken)
        => await versions.FindAsync(query.VersionId, cancellationToken) is { } version
            ? version
            : Failure.NotFound($"Wersja {query.VersionId} nie istnieje.");
}
