using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyFavorites;

[RequiresScope(MaterialsScopes.Activity)]
public sealed record GetMyFavorites(ExperienceCode? Experience, LanguageCode? Language, string? Cursor, int? Limit) : IRequest<Result<MyContentPage>>;
