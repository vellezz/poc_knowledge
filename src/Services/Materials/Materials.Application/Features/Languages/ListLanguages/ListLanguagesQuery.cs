using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Languages.ListLanguages;

public sealed record ListLanguagesQuery : IRequest<Result<ItemList<LanguageDto>>>;
