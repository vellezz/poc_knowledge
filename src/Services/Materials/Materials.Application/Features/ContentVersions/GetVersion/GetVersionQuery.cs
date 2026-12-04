using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.ContentVersions.GetVersion;

public sealed record GetVersionQuery(Guid VersionId) : IRequest<Result<VersionDetail>>;
