using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Search.SuggestContents;

public sealed record SuggestContentsQuery(ExperienceCode? Experience, LanguageCode? Language, string? Q) : IRequest<Result<IReadOnlyList<Suggestion>>>;
