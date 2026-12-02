using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Search.ReindexSearch;

public sealed record ReindexSearchCommand(LanguageCode? Language) : IRequest<Result<ReindexResult>>;
