using Materials.Domain.Library.Progress;

namespace Materials.Domain.Tests.Library.Progress;

public class CompletionPolicyTests
{
    private static readonly Guid Quiz1 = Guid.NewGuid();
    private static readonly Guid Quiz2 = Guid.NewGuid();

    [Fact]
    public void A_version_without_percent_and_without_quizzes_never_completes()
    {
        var policy = CompletionPolicy.Create(null, 60, []);

        policy.CanComplete.Should().BeFalse();
        policy.IsSatisfiedBy(100, 1000, 0).Should().BeFalse();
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
        => CompletionPolicy.Create(80, 60, []).IsSatisfiedBy(percent, seconds, 0).Should().Be(satisfied);

    [Fact]
    public void Every_required_quiz_must_be_passed_counting_each_once()
    {
        var policy = CompletionPolicy.Create(null, null, [Quiz1, Quiz2, Quiz1]);

        policy.RequiredQuizzes.Should().Equal(Quiz1, Quiz2);
        policy.IsSatisfiedBy(0, 0, 1).Should().BeFalse();
        policy.IsSatisfiedBy(0, 0, 2).Should().BeTrue();
    }

    [Fact]
    public void All_set_conditions_must_hold()
    {
        var policy = CompletionPolicy.Create(80, null, [Quiz1]);

        policy.IsSatisfiedBy(90, 0, 0).Should().BeFalse();
        policy.IsSatisfiedBy(70, 0, 1).Should().BeFalse();
        policy.IsSatisfiedBy(90, 0, 1).Should().BeTrue();
    }
}
