using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Search;

/// <summary>Przebudowa indeksu języka (<c>POST /admin/search/reindex</c>).</summary>
public sealed record ReindexSearch(string? Language) : IRequest<Result<ReindexResult>>;
