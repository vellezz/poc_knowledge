using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Search.ReindexSearch;

public sealed record ReindexSearch(LanguageCode? Language) : IRequest<Result<ReindexResult>>;
