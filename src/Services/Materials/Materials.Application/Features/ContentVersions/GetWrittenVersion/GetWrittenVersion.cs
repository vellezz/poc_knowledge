using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.ContentVersions.GetWrittenVersion;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetWrittenVersion(Guid VersionId) : IRequest<Result<WrittenVersion>>;
