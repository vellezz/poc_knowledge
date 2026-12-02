using Materials.Domain.Library.Learners;
using Materials.Domain.Library.Quizzes;
using static Materials.Domain.Tests.Library.ActivitySamples;

namespace Materials.Domain.Tests.Library.Learners;

/// <summary>Wiersz szeregujący użytkownika i zaliczone quizy jako fakty ukończenia.</summary>
public class LearnerTests
{
    [Fact]
    public void Touching_the_row_changes_it_to_the_command_time()
    {
        var learner = Learner.For(User);

        learner.Touch(T0);
        learner.Touch(T0.AddSeconds(1));

        (learner.UserId, learner.LastTouchedAt).Should().Be((User, T0.AddSeconds(1)));
    }

    [Fact]
    public void Every_touch_changes_the_row_even_in_the_same_clock_tick()
    {
        var learner = Learner.For(User);

        learner.Touch(T0);
        var afterFirst = (learner.TouchCount, learner.LastTouchedAt);
        learner.Touch(T0);

        (learner.TouchCount, learner.LastTouchedAt).Should().NotBe(afterFirst).And.Be((2, T0));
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
