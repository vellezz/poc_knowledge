using Materials.Domain.Library.Enrollments;
using Materials.Domain.Library.Enrollments.Events;
using Materials.Domain.Library.Learners;
using static Materials.Domain.Tests.Library.ActivitySamples;

namespace Materials.Domain.Tests.Library.Enrollments;

public class EnrollmentTests
{
    private static readonly Guid Lesson1Content = Guid.NewGuid();
    private static readonly Guid Lesson2Content = Guid.NewGuid();

    private static Learner LearnerWith(params (Guid Content, DateTimeOffset At)[] completed)
    {
        var learner = Learner.For(User);
        foreach (var (content, at) in completed)
            learner.NoteContentCompleted(content, at);
        return learner;
    }

    [Fact]
    public void Enrolling_raises_CourseEnrolled_with_the_language_of_the_course_version()
    {
        var course = Course(Lesson1Content);
        var enrollment = Enrollment.Enroll(User, course, T0);

        (enrollment.EnrolledAt, enrollment.CourseVersionId, enrollment.CompletedAt).Should().Be((T0, course.CourseVersionId, (DateTimeOffset?)null));
        enrollment.DomainEvents.Should().Equal(new CourseEnrolled(User, course.CourseId, course.CourseVersionId, "pl", T0));
    }

    [Fact]
    public void Re_enrolling_moves_to_the_new_version_keeps_EnrolledAt_and_the_same_version_changes_nothing()
    {
        var course = Course(Lesson1Content);
        var enrollment = Enrollment.Enroll(User, course, T0);
        var newer = course with { CourseVersionId = Guid.NewGuid() };

        enrollment.MoveTo(course, T0.AddDays(1)).IsSuccess.Should().BeTrue();
        enrollment.MovedAt.Should().BeNull();
        enrollment.MoveTo(newer, T0.AddDays(2)).IsSuccess.Should().BeTrue();

        (enrollment.CourseVersionId, enrollment.EnrolledAt, enrollment.MovedAt).Should().Be((newer.CourseVersionId, T0, (DateTimeOffset?)T0.AddDays(2)));
    }

    [Fact]
    public void Opening_a_lesson_needs_a_lesson_of_the_enrolled_version()
    {
        var course = Course(Lesson1Content, Lesson2Content);
        var enrollment = Enrollment.Enroll(User, course, T0);

        enrollment.OpenLesson(course, Guid.NewGuid()).Failure.Should().Be(EnrollmentErrors.UnknownLesson);
        enrollment.LastLessonId.Should().BeNull();

        enrollment.OpenLesson(course, course.Lessons[1].LessonId).IsSuccess.Should().BeTrue();
        enrollment.LastLessonId.Should().Be(course.Lessons[1].LessonId);
    }

    [Fact]
    public void A_course_completes_once_at_its_last_lesson_completion()
    {
        var course = Course(Lesson1Content, Lesson2Content, Lesson1Content);
        var enrollment = Enrollment.Enroll(User, course, T0);
        enrollment.ClearDomainEvents();

        enrollment.CompleteWhenLessonsCompleted(course, LearnerWith((Lesson1Content, T0.AddDays(1))));
        enrollment.CompletedAt.Should().BeNull();
        enrollment.CompleteWhenLessonsCompleted(course, LearnerWith((Lesson2Content, T0.AddDays(3)), (Lesson1Content, T0.AddDays(1))));
        enrollment.CompleteWhenLessonsCompleted(course, LearnerWith((Lesson2Content, T0.AddDays(4)), (Lesson1Content, T0.AddDays(4))));

        enrollment.CompletedAt.Should().Be(T0.AddDays(3));
        enrollment.DomainEvents.Should().Equal(new CourseCompleted(User, course.CourseId, course.CourseVersionId, "pl", T0.AddDays(3)));
    }

    [Fact]
    public void Lessons_completed_before_the_enrollment_or_the_move_complete_it_at_that_moment()
    {
        var course = Course(Lesson1Content);
        var learner = LearnerWith((Lesson1Content, T0));

        var enrolled = Enrollment.Enroll(User, course, T0.AddDays(1));
        enrolled.CompleteWhenLessonsCompleted(course, learner);
        enrolled.CompletedAt.Should().Be(T0.AddDays(1));

        var moved = Enrollment.Enroll(User, Course(Lesson2Content), T0.AddDays(1));
        moved.MoveTo(course with { CourseId = moved.CourseId }, T0.AddDays(2));
        moved.CompleteWhenLessonsCompleted(course with { CourseId = moved.CourseId }, learner);
        moved.CompletedAt.Should().Be(T0.AddDays(2));
    }

    [Fact]
    public void Facts_of_another_course_version_do_not_complete_the_enrollment()
    {
        var course = Course(Lesson1Content);
        var enrollment = Enrollment.Enroll(User, course, T0);

        enrollment.CompleteWhenLessonsCompleted(course with { CourseVersionId = Guid.NewGuid() }, LearnerWith((Lesson1Content, T0)));

        enrollment.CompletedAt.Should().BeNull();
    }

    [Fact]
    public void Lessons_teaching_the_same_content_count_once_and_a_version_without_lessons_never_completes()
    {
        var policy = CourseCompletionPolicy.For(Course(Lesson1Content, Lesson2Content, Lesson1Content));
        policy.RequiredContents.Should().Equal(Lesson1Content, Lesson2Content);
        policy.IsSatisfiedBy(1).Should().BeFalse();
        policy.IsSatisfiedBy(2).Should().BeTrue();

        var empty = CourseCompletionPolicy.For(Course());
        empty.CanComplete.Should().BeFalse();
        empty.IsSatisfiedBy(0).Should().BeFalse();
    }
}
