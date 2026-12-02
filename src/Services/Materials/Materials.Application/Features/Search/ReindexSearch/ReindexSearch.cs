using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Search.ReindexSearch;

/// <summary>Przebudowa indeksu języka (<c>POST /v1/editorial/search/reindex</c>).</summary>
public sealed record ReindexSearch(string? Language) : IRequest<Result<ReindexResult>>;
