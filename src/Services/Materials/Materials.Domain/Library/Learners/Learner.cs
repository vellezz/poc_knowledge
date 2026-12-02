using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Learners;

/// <summary>
/// Użytkownik jako uczestnik kursów: które materiały ukończył (z czasem ukończenia) i na które wersje kursów jest zapisany.
/// Jeden na użytkownika. To fakty, z których zapis na kurs (<c>Enrollment</c>) rozstrzyga ukończenie kursu.
/// </summary>
/// <remarks>
/// Ukończenie materiału, zapis na kurs i przeniesienie zapisu zmieniają ten jeden wiersz, więc wersja wiersza je szereguje:
/// dwie lekcje kończone równolegle, zapis na kurs w chwili kończenia ostatniej lekcji — przegrany wykonuje się ponownie i widzi
/// zmianę zwycięzcy. Pierwszy zapis wiersza dla użytkownika rozstrzyga indeks unikalny.
/// </remarks>
public sealed class Learner : AggregateRoot<LearnerId>
{
    private readonly List<CompletedContent> _completedContents = [];
    private readonly List<FollowedCourse> _followedCourses = [];

    private Learner()
    {
    }

    private Learner(LearnerId id, UserId userId)
        : base(id) => UserId = userId;

    public UserId UserId { get; private set; }

    /// <summary>Ukończone materiały z czasem ukończenia.</summary>
    public IReadOnlyList<CompletedContent> CompletedContents => _completedContents;

    /// <summary>Kursy, na które użytkownik jest zapisany, z wersją zapisu.</summary>
    public IReadOnlyList<FollowedCourse> FollowedCourses => _followedCourses;

    public static Learner For(UserId userId) => new(LearnerId.New(), userId);

    public bool HasCompleted(Guid contentId) => _completedContents.Exists(c => c.ContentId == contentId);

    /// <summary>Materiał ukończony (raz; ukończenie się nie przesuwa).</summary>
    public void NoteContentCompleted(Guid contentId, DateTimeOffset completedAt)
    {
        if (HasCompleted(contentId)) return;
        _completedContents.Add(new CompletedContent(contentId, completedAt));
    }

    /// <summary>Zapis na kurs albo jego przeniesienie na inną wersję; ta sama wersja niczego nie zmienia.</summary>
    public void NoteEnrollment(Guid courseId, Guid courseVersionId)
    {
        if (_followedCourses.Contains(new FollowedCourse(courseId, courseVersionId))) return;
        _followedCourses.RemoveAll(c => c.CourseId == courseId);
        _followedCourses.Add(new FollowedCourse(courseId, courseVersionId));
    }

    /// <summary>Ile z <paramref name="contentIds"/> użytkownik ukończył.</summary>
    public int CompletedAmong(IEnumerable<Guid> contentIds) => contentIds.Count(HasCompleted);

    /// <summary>Najpóźniejsze ukończenie spośród <paramref name="contentIds"/> albo <c>null</c>.</summary>
    public DateTimeOffset? LastCompletedAmong(IEnumerable<Guid> contentIds)
        => _completedContents.Where(c => contentIds.Contains(c.ContentId)).Select(c => (DateTimeOffset?)c.CompletedAt).Max();
}
