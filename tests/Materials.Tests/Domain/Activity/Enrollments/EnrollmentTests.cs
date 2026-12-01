using Materials.Activity.Domain.CatalogView;
using Materials.Activity.Domain.Enrollments;
using Materials.Activity.Domain.Enrollments.Events;
using static Materials.Tests.Domain.Activity.ActivitySamples;

namespace Materials.Tests.Domain.Activity.Enrollments;

public class EnrollmentTests
{
    private static readonly Guid Lesson1Content = Guid.NewGuid();
    private static readonly Guid Lesson2Content = Guid.NewGuid();

    private static CourseFacts Course(params Guid[] lessonContents)
        => new(Guid.NewGuid(), Guid.NewGuid(), "pl", [.. lessonContents.Select(c => new LessonFact(Guid.NewGuid(), c))], ["mental"]);

    [Fact]
    public void Enrolling_is_open_and_raises_CourseEnrolled_only_when_the_store_created_it()
    {
        var course = Course(Lesson1Content);
        var enrollment = Enrollment.Enroll(User, course, T0);

        (enrollment.IsOpen, enrollment.EnrolledAt, enrollment.CourseVersionId).Should().Be((true, T0, course.CourseVersionId));
        enrollment.DomainEvents.Should().BeEmpty();

        enrollment.RecordEnrolled(course);
        enrollment.DomainEvents.Should().Equal(new CourseEnrolled(User, course.CourseId, course.CourseVersionId, "pl", T0));
    }

    [Fact]
    public void Completion_is_recorded_once_with_the_language_of_the_course_version()
    {
        var course = Course(Lesson1Content);
        var enrollment = Enrollment.Enroll(User, course, T0);

        enrollment.RecordCompleted(course, T0.AddDays(1));

        (enrollment.IsOpen, enrollment.CompletedAt).Should().Be((false, (DateTimeOffset?)T0.AddDays(1)));
        enrollment.DomainEvents.Should().Equal(new CourseCompleted(User, course.CourseId, course.CourseVersionId, "pl", T0.AddDays(1)));
        var again = () => enrollment.RecordCompleted(course, T0.AddDays(2));
        again.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Facts_of_another_course_version_are_a_programming_error()
    {
        var enrollment = Enrollment.Enroll(User, Course(Lesson1Content), T0);
        var record = () => enrollment.RecordCompleted(Course(Lesson1Content), T0);
        record.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void A_course_completes_when_every_lesson_content_is_completed_counting_repeated_contents_once()
    {
        var policy = CourseCompletionPolicy.For(Course(Lesson1Content, Lesson2Content, Lesson1Content));

        policy.RequiredContents.Should().Equal(Lesson1Content, Lesson2Content);
        policy.IsSatisfiedBy(1).Should().BeFalse();
        policy.IsSatisfiedBy(2).Should().BeTrue();
    }

    [Fact]
    public void A_course_version_without_lessons_never_completes()
    {
        var policy = CourseCompletionPolicy.For(Course());

        policy.CanComplete.Should().BeFalse();
        policy.IsSatisfiedBy(0).Should().BeFalse();
    }
}
