using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Search.SuggestContents;

public sealed record SuggestContentsQuery(string? Experience, string? Language, string? Q) : IRequest<Result<IReadOnlyList<Suggestion>>>;
