using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.Features.Library.Checklists.MarkChecklistItem;
using Materials.Application.Features.Library.Enrollments.EnrollInCourse;
using Materials.Application.Features.Library.Enrollments.OpenLesson;
using Materials.Application.Features.Library.Favorites.AddFavorite;
using Materials.Application.Features.Library.Favorites.RemoveFavorite;
using Materials.Application.Features.Library.Progress.OpenContent;
using Materials.Application.Features.Library.Progress.RecordProgress;
using Materials.Application.Features.Library.Ratings.RateContent;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

/// <summary>Zdarzenie klienta jako komenda jego przypadku użycia: jeden typ zdarzenia — jedna komenda.</summary>
internal static class ClientEventCommands
{
    public static bool IsKnownType(string type) => type is ClientEventTypes.ContentOpened or ClientEventTypes.Progress
        or ClientEventTypes.ChecklistItem or ClientEventTypes.Rating or ClientEventTypes.FavoriteAdded or ClientEventTypes.FavoriteRemoved
        or ClientEventTypes.CourseEnrolled or ClientEventTypes.LessonOpened;

    /// <summary>
    /// Komenda zdarzenia znanego typu albo <c>null</c>, gdy brakuje pola, którego typ wymaga (<c>invalid_value</c>). Pól, których
    /// typ nie używa, się nie sprawdza; zakresy wartości sprawdzają walidatory komend.
    /// </summary>
    /// <param name="occurredAt">Czas zdarzenia przycięty do czasu serwera.</param>
    public static ICommand? From(ClientEvent e, ExperienceCode experience, DateTimeOffset occurredAt) => e.Type switch
    {
        ClientEventTypes.ContentOpened => e is { ContentId: { } c, VersionId: { } v }
            ? new OpenContent(e.ClientEventId, occurredAt, experience, c, v)
            : null,
        ClientEventTypes.Progress => e is { ContentId: { } c, VersionId: { } v }
            ? new RecordProgress(e.ClientEventId, occurredAt, experience, c, v, e.ProgressPercent, e.Position, e.TimeSpentSecDelta)
            : null,
        ClientEventTypes.ChecklistItem => e is { ContentId: { } c, VersionId: { } v, BlockId: { } block, ItemId: { } item, Done: { } done }
            ? new MarkChecklistItem(e.ClientEventId, occurredAt, experience, c, v, block, item, done)
            : null,
        ClientEventTypes.Rating => e is { ContentId: { } c, Rating: { } rating }
            ? new RateContent(e.ClientEventId, occurredAt, experience, c, rating)
            : null,
        ClientEventTypes.FavoriteAdded => e is { ContentId: { } c } ? new AddFavorite(e.ClientEventId, occurredAt, experience, c) : null,
        ClientEventTypes.FavoriteRemoved => e is { ContentId: { } c } ? new RemoveFavorite(e.ClientEventId, c) : null,
        ClientEventTypes.CourseEnrolled => e is { CourseId: { } course, CourseVersionId: { } version }
            ? new EnrollInCourse(e.ClientEventId, occurredAt, experience, course, version)
            : null,
        ClientEventTypes.LessonOpened => e is { CourseId: { } course, LessonId: { } lesson }
            ? new OpenLesson(e.ClientEventId, experience, course, lesson)
            : null,
        _ => null,
    };
}
