using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Workflow;

/// <summary>Porównanie dwóch wersji (<c>GET /v1/editorial/versions/compare</c>).</summary>
public sealed record CompareVersions(Guid? Left, Guid? Right) : IRequest<Result<VersionComparison>>;
