using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Reading;

/// <summary>Wersje używające kodu, dla panelu (<c>GET /v1/editorial/where-used</c>).</summary>
public sealed record FindWhereUsed(string? Kind, string? Code) : IRequest<Result<IReadOnlyList<WhereUsedItem>>>;
