using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Workflow;

/// <summary>Porównanie dwóch wersji (<c>GET /admin/versions/compare</c>).</summary>
public sealed record CompareVersions(Guid? Left, Guid? Right) : IRequest<Result<VersionComparison>>;
