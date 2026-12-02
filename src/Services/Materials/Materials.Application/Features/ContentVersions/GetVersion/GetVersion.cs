using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.ContentVersions.GetVersion;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetVersion(Guid VersionId) : IRequest<Result<VersionDetail>>;
