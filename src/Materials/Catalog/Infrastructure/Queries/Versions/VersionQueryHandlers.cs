using Materials.Catalog.Application.Features.Versions;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Infrastructure.Queries.Versions;

internal sealed class VersionQueryHandlers(ContentVersionQueries queries)
    : IRequestHandler<GetVersion, Result<VersionDetail>>
{
    public Task<Result<VersionDetail>> Handle(GetVersion request, CancellationToken ct)
        => queries.GetAsync(request.VersionId, ct);
}
