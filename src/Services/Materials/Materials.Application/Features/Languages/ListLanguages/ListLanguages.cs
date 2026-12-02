using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Languages.ListLanguages;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record ListLanguages : IRequest<Result<ItemList<LanguageDto>>>;
