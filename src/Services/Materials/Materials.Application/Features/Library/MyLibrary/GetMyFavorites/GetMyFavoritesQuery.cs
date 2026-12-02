using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyFavorites;

public sealed record GetMyFavoritesQuery(ExperienceCode? Experience, LanguageCode? Language, string? Cursor, int? Limit) : IRequest<Result<MyContentPage>>;
