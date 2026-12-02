using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Dictionaries;

public sealed record ListLanguages : IRequest<Result<ItemList<LanguageDto>>>;
