using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Versions;

/// <summary>Wersja dla panelu (<c>GET /admin/versions/{id}</c>).</summary>
public sealed record GetVersion(Guid VersionId) : IRequest<Result<VersionDetail>>;

internal sealed class VersionRequestHandlers(ContentVersionService service)
    : IRequestHandler<GetVersion, Result<VersionDetail>>
{
    public Task<Result<VersionDetail>> Handle(GetVersion request, CancellationToken ct)
        => service.GetAsync(request.VersionId, ct);
}
