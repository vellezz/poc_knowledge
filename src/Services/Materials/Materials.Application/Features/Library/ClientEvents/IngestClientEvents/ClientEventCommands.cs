using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.Features.Library.Checklists.MarkChecklistItem;
using Materials.Application.Features.Library.Enrollments.EnrollInCourse;
using Materials.Application.Features.Library.Enrollments.OpenLesson;
using Materials.Application.Features.Library.Favorites.AddCourseFavorite;
using Materials.Application.Features.Library.Favorites.AddFavorite;
using Materials.Application.Features.Library.Favorites.RemoveFavorite;
using Materials.Application.Features.Library.Progress.OpenContent;
using Materials.Application.Features.Library.Progress.RecordProgress;
using Materials.Application.Features.Library.Ratings.RateContent;
using Materials.Domain.Codes;
using Materials.Domain.Library.Favorites;

namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

internal static class ClientEventCommands
{
    public static bool IsKnownType(string type) => type is ClientEventTypes.ContentOpened or ClientEventTypes.Progress
        or ClientEventTypes.ChecklistItem or ClientEventTypes.Rating or ClientEventTypes.FavoriteAdded or ClientEventTypes.FavoriteRemoved
        or ClientEventTypes.CourseFavoriteAdded or ClientEventTypes.CourseFavoriteRemoved
        or ClientEventTypes.CourseEnrolled or ClientEventTypes.LessonOpened;

    public static ICommand? From(ClientEvent e, ExperienceCode experience, DateTimeOffset occurredAt) => e.Type switch
    {
        ClientEventTypes.ContentOpened => e is { ContentId: { } c, VersionId: { } v }
            ? new OpenContentCommand(e.ClientEventId, occurredAt, experience, c, v)
            : null,
        ClientEventTypes.Progress => e is { ContentId: { } c, VersionId: { } v }
            ? new RecordProgressCommand(e.ClientEventId, occurredAt, experience, c, v, e.ProgressPercent, e.Position, e.TimeSpentSecDelta)
            : null,
        ClientEventTypes.ChecklistItem => e is { ContentId: { } c, VersionId: { } v, BlockId: { } block, ItemId: { } item, Done: { } done }
            ? new MarkChecklistItemCommand(e.ClientEventId, occurredAt, experience, c, v, block, item, done)
            : null,
        ClientEventTypes.Rating => e is { ContentId: { } c, Rating: { } rating }
            ? new RateContentCommand(e.ClientEventId, occurredAt, experience, c, rating)
            : null,
        ClientEventTypes.FavoriteAdded => e is { ContentId: { } c } ? new AddFavoriteCommand(e.ClientEventId, occurredAt, experience, c) : null,
        ClientEventTypes.FavoriteRemoved => e is { ContentId: { } c } ? new RemoveFavoriteCommand(e.ClientEventId, FavoriteKind.Content, c) : null,
        ClientEventTypes.CourseFavoriteAdded => e is { CourseId: { } course }
            ? new AddCourseFavoriteCommand(e.ClientEventId, occurredAt, experience, course)
            : null,
        ClientEventTypes.CourseFavoriteRemoved => e is { CourseId: { } course }
            ? new RemoveFavoriteCommand(e.ClientEventId, FavoriteKind.Course, course)
            : null,
        ClientEventTypes.CourseEnrolled => e is { CourseId: { } course, CourseVersionId: { } version }
            ? new EnrollInCourseCommand(e.ClientEventId, occurredAt, experience, course, version)
            : null,
        ClientEventTypes.LessonOpened => e is { CourseId: { } course, LessonId: { } lesson }
            ? new OpenLessonCommand(e.ClientEventId, experience, course, lesson)
            : null,
        _ => null,
    };
}
