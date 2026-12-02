using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.ContentVersions.CompareVersions;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record CompareVersions(Guid? Left, Guid? Right) : IRequest<Result<VersionComparison>>;
