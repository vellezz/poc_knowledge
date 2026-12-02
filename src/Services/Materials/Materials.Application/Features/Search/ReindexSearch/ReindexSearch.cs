using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Search.ReindexSearch;

/// <summary>Przebudowa indeksu języka (<c>POST /v1/editorial/search/reindex</c>).</summary>
[RequiresScope(MaterialsScopes.SearchReindex)]
public sealed record ReindexSearch(LanguageCode? Language) : IRequest<Result<ReindexResult>>;
