using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading.FindWhereUsed;

public sealed record FindWhereUsedQuery(string? Kind, string? Code) : IRequest<Result<IReadOnlyList<WhereUsedItem>>>;
