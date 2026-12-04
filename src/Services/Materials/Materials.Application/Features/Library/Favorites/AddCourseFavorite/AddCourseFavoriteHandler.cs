using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.Favorites;
using MediatR;

namespace Materials.Application.Features.Library.Favorites.AddCourseFavorite;

internal sealed class AddCourseFavoriteHandler(
    IFavoriteRepository favorites, ICatalogFacts catalog, ICurrentUser user)
    : IRequestHandler<AddCourseFavoriteCommand, Result>
{
    public async Task<Result> Handle(AddCourseFavoriteCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        var course = await catalog.GetCourseAsync(command.CourseId, cancellationToken);
        if (course is null) return LibraryErrors.UnknownCourse;
        if (!course.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        if (await favorites.FindAsync(userId, FavoriteKind.Course, command.CourseId, cancellationToken) is not null) return Result.Success();
        favorites.Add(Favorite.Add(userId, FavoriteKind.Course, command.CourseId, command.OccurredAt));
        return Result.Success();
    }
}
