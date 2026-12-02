using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Languages.ListLanguages;

public sealed record ListLanguages : IRequest<Result<ItemList<LanguageDto>>>;
