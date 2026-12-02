using Materials.Application.Features.Versions;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Infrastructure.Features.Versions;

internal sealed class VersionQueryHandlers(ContentVersionQueries queries)
    : IRequestHandler<GetVersion, Result<VersionDetail>>
{
    public Task<Result<VersionDetail>> Handle(GetVersion request, CancellationToken ct)
        => queries.GetAsync(request.VersionId, ct);
}
