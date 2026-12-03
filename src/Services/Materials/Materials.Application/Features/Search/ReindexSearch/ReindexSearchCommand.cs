using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Search.ReindexSearch;

public sealed record ReindexSearchCommand(string? Language) : IRequest<Result<ReindexResult>>;
