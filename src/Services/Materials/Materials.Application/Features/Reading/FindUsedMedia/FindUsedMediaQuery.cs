using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading.FindUsedMedia;

/// <summary>Which files are used, by the rule of "where used": withdrawn versions do not count. Of the given ones, or all; by one content, or by anything.</summary>
public sealed record FindUsedMediaQuery(IReadOnlyList<string>? Codes, Guid? ContentId = null) : IRequest<Result<ItemList<string>>>;
