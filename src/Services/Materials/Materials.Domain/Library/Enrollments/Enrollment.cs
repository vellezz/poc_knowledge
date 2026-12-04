using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments.Events;
using Materials.Domain.Library.Progress;

namespace Materials.Domain.Library.Enrollments;

public sealed class Enrollment : AggregateRoot<EnrollmentId>
{
    private Enrollment()
    {
    }

    private Enrollment(EnrollmentId id, UserId userId, Guid courseId, Guid courseVersionId, DateTimeOffset enrolledAt)
        : base(id)
    {
        UserId = userId;
        CourseId = courseId;
        CourseVersionId = courseVersionId;
        EnrolledAt = enrolledAt;
    }

    public UserId UserId { get; private set; }

    public Guid CourseId { get; private set; }

    public Guid CourseVersionId { get; private set; }

    public Guid? LastLessonId { get; private set; }

    public DateTimeOffset EnrolledAt { get; private set; }

    public DateTimeOffset? MovedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public static Enrollment Enroll(UserId userId, CourseFacts course, DateTimeOffset at)
    {
        var enrollment = new Enrollment(EnrollmentId.New(), userId, course.CourseId, course.CourseVersionId, at);
        enrollment.Raise(new CourseEnrolled(userId, course.CourseId, course.CourseVersionId, course.Language, at));
        return enrollment;
    }

    public void MoveTo(CourseFacts course, DateTimeOffset at)
    {
        if (course.CourseVersionId == CourseVersionId) return;
        CourseVersionId = course.CourseVersionId;
        MovedAt = at;
    }

    public Result OpenLesson(CourseFacts course, Guid lessonId)
    {
        if (!course.HasLesson(lessonId)) return EnrollmentErrors.UnknownLesson;
        LastLessonId = lessonId;
        return Result.Success();
    }

    public void CompleteWhenLessonsCompleted(CourseFacts course, IReadOnlyCollection<CompletedContent> completed)
    {
        if (CompletedAt is not null) return;
        if (course.CourseVersionId != CourseVersionId) return;
        var policy = course.Completion;
        var lessons = completed.Where(c => policy.RequiredContents.Contains(c.ContentId)).ToList();
        if (!policy.IsSatisfiedBy(lessons.Select(c => c.ContentId).Distinct().Count())) return;
        var lastLesson = lessons.Max(c => c.CompletedAt);
        var inVersionSince = MovedAt ?? EnrolledAt;
        CompletedAt = lastLesson > inVersionSince ? lastLesson : inVersionSince;
        Raise(new CourseCompleted(UserId, CourseId, CourseVersionId, course.Language, CompletedAt.Value));
    }
}
