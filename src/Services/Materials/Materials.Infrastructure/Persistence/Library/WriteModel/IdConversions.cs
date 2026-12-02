using Materials.Domain.Library.Checklists;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments;
using Materials.Domain.Library.Favorites;
using Materials.Domain.Library.Quizzes;
using Materials.Domain.Library.Ratings;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Infrastructure.Persistence.Library.WriteModel;

/// <summary>Konwertery identyfikatorów i obiektów wartości modelu zapisu na kolumny bez zmian (<c>uniqueidentifier</c>, tekst, liczba).</summary>
internal static class IdConversions
{
    public static readonly ValueConverter<UserId, string> UserId = new(id => id.Value, value => Domain.Library.Common.UserId.From(value));

    public static readonly ValueConverter<ProcessedClientEventId, Guid> ProcessedClientEventId =
        new(id => id.Value, value => Domain.Library.ClientEvents.ProcessedClientEventId.From(value));

    public static readonly ValueConverter<FavoriteId, Guid> FavoriteId = new(id => id.Value, value => Domain.Library.Favorites.FavoriteId.From(value));

    public static readonly ValueConverter<ContentRatingId, Guid> ContentRatingId = new(id => id.Value, value => Domain.Library.Ratings.ContentRatingId.From(value));

    public static readonly ValueConverter<Rating, int> Rating = new(rating => rating.Value, value => Domain.Library.Ratings.Rating.FromTrusted(value));

    public static readonly ValueConverter<ChecklistStateId, Guid> ChecklistStateId = new(id => id.Value, value => Domain.Library.Checklists.ChecklistStateId.From(value));

    public static readonly ValueConverter<QuizCompletionId, Guid> QuizCompletionId = new(id => id.Value, value => Domain.Library.Quizzes.QuizCompletionId.From(value));

    public static readonly ValueConverter<EnrollmentId, Guid> EnrollmentId = new(id => id.Value, value => Domain.Library.Enrollments.EnrollmentId.From(value));
}
