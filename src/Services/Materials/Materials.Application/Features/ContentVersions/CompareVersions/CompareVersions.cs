using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.ContentVersions.CompareVersions;

/// <summary>Porównanie dwóch wersji (<c>GET /v1/editorial/versions/compare</c>).</summary>
public sealed record CompareVersions(Guid? Left, Guid? Right) : IRequest<Result<VersionComparison>>;
