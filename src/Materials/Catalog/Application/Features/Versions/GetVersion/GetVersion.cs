using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Versions;

/// <summary>Wersja dla panelu (<c>GET /v1/editorial/versions/{id}</c>).</summary>
public sealed record GetVersion(Guid VersionId) : IRequest<Result<VersionDetail>>;
