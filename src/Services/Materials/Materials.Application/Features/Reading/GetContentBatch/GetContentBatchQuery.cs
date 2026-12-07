using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading.GetContentBatch;

public sealed record GetContentBatchQuery(string? Experience, string? Language, IReadOnlyList<Guid>? Ids)
    : IRequest<Result<IReadOnlyList<ContentSummary>>>;
