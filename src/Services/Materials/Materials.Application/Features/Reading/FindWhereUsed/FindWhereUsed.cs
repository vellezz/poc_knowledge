using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading.FindWhereUsed;

/// <summary>Wersje używające kodu, dla panelu (<c>GET /v1/editorial/where-used</c>).</summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record FindWhereUsed(string? Kind, string? Code) : IRequest<Result<IReadOnlyList<WhereUsedItem>>>;
