using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.ContentVersions.GetWrittenVersion;

public sealed record GetWrittenVersion(Guid VersionId) : IRequest<Result<WrittenVersion>>;
