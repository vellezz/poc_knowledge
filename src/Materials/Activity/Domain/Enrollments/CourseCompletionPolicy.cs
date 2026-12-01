using Materials.Activity.Domain.CatalogView;

namespace Materials.Activity.Domain.Enrollments;

/// <summary>
/// Warunek ukończenia kursu w wersji zapisu: użytkownik ukończył materiał każdej lekcji (materiał powtarzający się w kilku
/// lekcjach liczy się raz). Wersja bez lekcji nigdy się nie kończy. Liczą się ukończenia sprzed zapisu na kurs.
/// </summary>
public sealed class CourseCompletionPolicy
{
    private CourseCompletionPolicy(IReadOnlyList<Guid> requiredContents) => RequiredContents = requiredContents;

    /// <summary>Materiały lekcji, bez powtórzeń.</summary>
    public IReadOnlyList<Guid> RequiredContents { get; }

    public bool CanComplete => RequiredContents.Count > 0;

    public static CourseCompletionPolicy For(CourseFacts course) => new([.. course.Lessons.Select(l => l.ContentId).Distinct()]);

    /// <param name="completedRequired">Ile z <see cref="RequiredContents"/> użytkownik ukończył.</param>
    public bool IsSatisfiedBy(int completedRequired) => CanComplete && completedRequired >= RequiredContents.Count;
}
