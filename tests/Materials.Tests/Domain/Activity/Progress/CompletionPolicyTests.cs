using Materials.Activity.Domain.Progress;
using static Materials.Tests.Domain.Activity.ActivitySamples;

namespace Materials.Tests.Domain.Activity.Progress;

public class CompletionPolicyTests
{
    private static readonly Guid Quiz1 = Guid.NewGuid();
    private static readonly Guid Quiz2 = Guid.NewGuid();

    private static ProgressSnapshot State(int percent, long seconds)
        => ProgressSnapshot.Start(Entry(Version(), T0)) with { ProgressPercent = percent, TimeSpentSec = seconds };

    [Fact]
    public void A_version_without_percent_and_without_quizzes_never_completes()
    {
        var policy = CompletionPolicy.Create(null, 60, []);

        policy.CanComplete.Should().BeFalse();
        policy.IsSatisfiedBy(State(100, 1000), []).Should().BeFalse();
    }

    [Fact]
    public void Minimum_time_alone_is_not_a_condition_it_belongs_to_the_reading_threshold()
    {
        CompletionPolicy.Create(null, 60, [Quiz1]).RequiredSeconds.Should().BeNull();
        CompletionPolicy.Create(80, 60, []).RequiredSeconds.Should().Be(60);
    }

    [Theory]
    [InlineData(80, 60, true)]
    [InlineData(79, 60, false)]
    [InlineData(80, 59, false)]
    [InlineData(100, 1000, true)]
    public void The_reading_threshold_needs_both_percent_and_time(int percent, long seconds, bool satisfied)
        => CompletionPolicy.Create(80, 60, []).IsSatisfiedBy(State(percent, seconds), []).Should().Be(satisfied);

    [Fact]
    public void Every_required_quiz_must_be_passed_and_other_quizzes_do_not_count()
    {
        var policy = CompletionPolicy.Create(null, null, [Quiz1, Quiz2, Quiz1]);

        policy.RequiredQuizzes.Should().Equal(Quiz1, Quiz2);
        policy.IsSatisfiedBy(State(0, 0), [Quiz1]).Should().BeFalse();
        policy.IsSatisfiedBy(State(0, 0), [Quiz1, Guid.NewGuid()]).Should().BeFalse();
        policy.IsSatisfiedBy(State(0, 0), [Quiz2, Quiz1]).Should().BeTrue();
        policy.QuizzesSatisfied(1).Should().BeFalse();
        policy.QuizzesSatisfied(2).Should().BeTrue();
    }

    [Fact]
    public void All_set_conditions_must_hold()
    {
        var policy = CompletionPolicy.Create(80, null, [Quiz1]);

        policy.IsSatisfiedBy(State(90, 0), []).Should().BeFalse();
        policy.IsSatisfiedBy(State(70, 0), [Quiz1]).Should().BeFalse();
        policy.IsSatisfiedBy(State(90, 0), [Quiz1]).Should().BeTrue();
    }

    [Fact]
    public void Completion_happens_once_and_does_not_move()
    {
        var policy = CompletionPolicy.Create(80, null, []);
        var state = State(90, 0).CompleteIfSatisfied(policy, [], T0.AddMinutes(1));

        (state.Status, state.CompletedAt).Should().Be((UserContentStatus.Completed, (DateTimeOffset?)T0.AddMinutes(1)));
        state.CompleteIfSatisfied(policy, [], T0.AddMinutes(5)).CompletedAt.Should().Be(T0.AddMinutes(1));
        State(50, 0).CompleteIfSatisfied(policy, [], T0).Status.Should().Be(UserContentStatus.Started);
    }
}
