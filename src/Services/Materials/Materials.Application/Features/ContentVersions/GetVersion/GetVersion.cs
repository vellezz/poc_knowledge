using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.ContentVersions.GetVersion;

/// <summary>Wersja dla panelu (<c>GET /v1/editorial/versions/{id}</c>).</summary>
public sealed record GetVersion(Guid VersionId) : IRequest<Result<VersionDetail>>;
