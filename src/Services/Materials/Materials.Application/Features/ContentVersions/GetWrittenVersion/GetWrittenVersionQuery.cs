using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.ContentVersions.GetWrittenVersion;

public sealed record GetWrittenVersionQuery(Guid VersionId) : IRequest<Result<WrittenVersion>>;
