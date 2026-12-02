using Materials.Domain.Library.CatalogView;

namespace Materials.Domain.Library.Enrollments;

public sealed class CourseCompletionPolicy
{
    private CourseCompletionPolicy(IReadOnlyList<Guid> requiredContents) => RequiredContents = requiredContents;

    public IReadOnlyList<Guid> RequiredContents { get; }

    public bool CanComplete => RequiredContents.Count > 0;

    public static CourseCompletionPolicy For(CourseFacts course) => new([.. course.Lessons.Select(l => l.ContentId).Distinct()]);

    public bool IsSatisfiedBy(int completedRequired) => CanComplete && completedRequired >= RequiredContents.Count;
}
