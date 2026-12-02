using Materials.Domain.Library.Learners;
using Materials.Domain.Library.Quizzes;
using static Materials.Domain.Tests.Library.ActivitySamples;

namespace Materials.Domain.Tests.Library.Learners;

/// <summary>Uczestnik kursów (ukończone materiały, obserwowane kursy) i zaliczone quizy jako fakty ukończenia.</summary>
public class LearnerTests
{
    [Fact]
    public void A_content_completion_is_noted_once_and_keeps_its_first_time()
    {
        var content = Guid.NewGuid();
        var learner = Learner.For(User);

        learner.NoteContentCompleted(content, T0);
        learner.NoteContentCompleted(content, T0.AddDays(1));

        learner.CompletedContents.Should().Equal(new CompletedContent(content, T0));
        learner.HasCompleted(content).Should().BeTrue();
    }

    [Fact]
    public void Completed_lessons_are_counted_among_the_asked_contents_with_the_latest_time()
    {
        var (a, b, c) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var learner = Learner.For(User);
        learner.NoteContentCompleted(a, T0.AddMinutes(5));
        learner.NoteContentCompleted(c, T0.AddMinutes(9));

        learner.CompletedAmong([a, b]).Should().Be(1);
        learner.LastCompletedAmong([a, b]).Should().Be(T0.AddMinutes(5));
        learner.LastCompletedAmong([b]).Should().BeNull();
    }

    [Fact]
    public void An_enrollment_follows_one_version_per_course_and_a_move_replaces_it()
    {
        var (course, v1, v2) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var learner = Learner.For(User);

        learner.NoteEnrollment(course, v1);
        learner.NoteEnrollment(course, v1);
        learner.NoteEnrollment(course, v2);

        learner.FollowedCourses.Should().Equal(new FollowedCourse(course, v2));
    }

    [Fact]
    public void Passed_quizzes_count_only_the_asked_ones_and_keep_the_earliest_pass()
    {
        var (q1, q2, other) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var passed = PassedQuizzes.Of([
            QuizCompletion.Record(User, q1, T0.AddMinutes(5)), QuizCompletion.Record(User, q1, T0.AddMinutes(1)),
            QuizCompletion.Record(User, other, T0.AddMinutes(9)),
        ]);

        passed.CountOf([q1, q2]).Should().Be(1);
        passed.LastOf([q1, q2]).Should().Be(T0.AddMinutes(1));
        passed.LastOf([q2]).Should().BeNull();
    }
}
