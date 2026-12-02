using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.ContentVersions.CompareVersions;

public sealed record CompareVersions(Guid? Left, Guid? Right) : IRequest<Result<VersionComparison>>;
