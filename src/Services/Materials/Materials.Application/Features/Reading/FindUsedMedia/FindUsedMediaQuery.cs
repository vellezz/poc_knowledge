using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading.FindUsedMedia;

/// <summary>Which of the given files are used, by the rule of "where used": withdrawn versions do not count.</summary>
public sealed record FindUsedMediaQuery(IReadOnlyList<string>? Codes) : IRequest<Result<ItemList<string>>>;
