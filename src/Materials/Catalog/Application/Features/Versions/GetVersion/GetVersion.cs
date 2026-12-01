using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Versions;

/// <summary>Wersja dla panelu (<c>GET /admin/versions/{id}</c>).</summary>
public sealed record GetVersion(Guid VersionId) : IRequest<Result<VersionDetail>>;
