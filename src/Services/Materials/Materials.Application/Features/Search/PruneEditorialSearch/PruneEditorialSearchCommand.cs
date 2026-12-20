using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Search.PruneEditorialSearch;

/// <summary>Takes out of the index of the panel the versions that no longer exist; answers how many there were.</summary>
public sealed record PruneEditorialSearchCommand : IRequest<Result<int>>;
