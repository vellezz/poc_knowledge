using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading.FindWhereUsed;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record FindWhereUsed(string? Kind, string? Code) : IRequest<Result<IReadOnlyList<WhereUsedItem>>>;
