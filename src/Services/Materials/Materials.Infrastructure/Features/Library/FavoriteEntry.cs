using Materials.Domain.Library.Favorites;

namespace Materials.Infrastructure.Features.Library;

internal sealed record FavoriteEntry(FavoriteKind Kind, Guid SubjectId, DateTimeOffset At)
{
    public ActivityKey Key => new(At, SubjectId);
}
