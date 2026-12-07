using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using MediatR;

namespace Materials.Application.Features.Reading.GetOfflinePackage;

public sealed record GetOfflinePackageQuery(string? Experience, string? Language, Guid ContentId) : IRequest<Result<OfflinePackage>>;
