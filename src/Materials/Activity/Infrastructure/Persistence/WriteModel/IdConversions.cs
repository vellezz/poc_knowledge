using Materials.Activity.Domain.Checklists;
using Materials.Activity.Domain.ClientEvents;
using Materials.Activity.Domain.Common;
using Materials.Activity.Domain.Enrollments;
using Materials.Activity.Domain.Favorites;
using Materials.Activity.Domain.Quizzes;
using Materials.Activity.Domain.Ratings;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Activity.Infrastructure.Persistence.WriteModel;

/// <summary>Konwertery identyfikatorów i obiektów wartości modelu zapisu na kolumny bez zmian (<c>uniqueidentifier</c>, tekst, liczba).</summary>
internal static class IdConversions
{
    public static readonly ValueConverter<UserId, string> UserId = new(id => id.Value, value => Domain.Common.UserId.From(value));

    public static readonly ValueConverter<ProcessedClientEventId, Guid> ProcessedClientEventId =
        new(id => id.Value, value => Domain.ClientEvents.ProcessedClientEventId.From(value));

    public static readonly ValueConverter<FavoriteId, Guid> FavoriteId = new(id => id.Value, value => Domain.Favorites.FavoriteId.From(value));

    public static readonly ValueConverter<ContentRatingId, Guid> ContentRatingId = new(id => id.Value, value => Domain.Ratings.ContentRatingId.From(value));

    public static readonly ValueConverter<Rating, int> Rating = new(rating => rating.Value, value => Domain.Ratings.Rating.FromTrusted(value));

    public static readonly ValueConverter<ChecklistStateId, Guid> ChecklistStateId = new(id => id.Value, value => Domain.Checklists.ChecklistStateId.From(value));

    public static readonly ValueConverter<QuizCompletionId, Guid> QuizCompletionId = new(id => id.Value, value => Domain.Quizzes.QuizCompletionId.From(value));

    public static readonly ValueConverter<EnrollmentId, Guid> EnrollmentId = new(id => id.Value, value => Domain.Enrollments.EnrollmentId.From(value));
}
