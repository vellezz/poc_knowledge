using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyFavorites;

public sealed record GetMyFavoritesQuery(string? Experience, string? Language, string? Cursor, int? Limit) : IRequest<Result<Page<MyFavoriteItem>>>;
