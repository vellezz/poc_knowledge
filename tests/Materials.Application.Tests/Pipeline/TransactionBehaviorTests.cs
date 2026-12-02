using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.Tests.Fakes;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Tests.Pipeline;

public class TransactionBehaviorTests
{
    private sealed record Rerunnable : ICommand<Result<string>>, IRerunnableCommand;

    private sealed record OneShot : ICommand<Result<string>>;

    private readonly FakeUnitOfWork _unitOfWork = new();
    private int _handled;

    private Task<Result<string>> RunAsync<TRequest>(TRequest request, Func<Result<string>>? handler = null)
        where TRequest : ICommand<Result<string>>
        => new TransactionBehavior<TRequest, Result<string>>(_unitOfWork, new FakePersistenceErrors()).Handle(request, _ =>
        {
            _handled++;
            _unitOfWork.Log.Add("handle");
            return Task.FromResult(handler?.Invoke() ?? "ok");
        }, TestContext.Current.CancellationToken);

    [Fact]
    public async Task A_successful_command_is_handled_saved_and_committed_inside_one_transaction()
    {
        var result = await RunAsync(new OneShot());

        result.Value.Should().Be("ok");
        _unitOfWork.Log.Should().Equal("begin", "handle", "save", "commit");
    }

    [Fact]
    public async Task A_refused_command_saves_nothing_and_rolls_back()
    {
        var result = await RunAsync(new Rerunnable(), () => Failure.NotFound("Nie ma."));

        result.Failure!.Kind.Should().Be(FailureKind.NotFound);
        _unitOfWork.Log.Should().Equal("begin", "handle", "discard", "rollback");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_rerunnable_command_that_lost_a_race_is_handled_again_on_fresh_state(bool staleWrite)
    {
        _unitOfWork.SaveFailures.Enqueue(staleWrite ? new StaleWriteException() : new DuplicateKeyException());

        var result = await RunAsync(new Rerunnable());

        result.Value.Should().Be("ok");
        _unitOfWork.Log.Should().Equal("begin", "handle", "save", "rollback", "discard", "begin", "handle", "save", "commit");
    }

    [Fact]
    public async Task The_second_run_may_be_refused_by_the_rules()
    {
        _unitOfWork.SaveFailures.Enqueue(new StaleWriteException());

        var result = await RunAsync(new Rerunnable(), () => _handled == 1 ? "ok" : Failure.Conflict("invalid_transition", "Już nie."));

        result.Failure!.Code.Should().Be("invalid_transition");
        _unitOfWork.Log.Should().NotContain("commit");
    }

    [Fact]
    public async Task Attempts_are_bounded_and_end_in_a_concurrency_conflict()
    {
        for (var i = 0; i < 10; i++)
        {
            _unitOfWork.SaveFailures.Enqueue(new StaleWriteException());
        }

        var result = await RunAsync(new Rerunnable());

        result.Failure!.Code.Should().Be("concurrency_conflict");
        _handled.Should().Be(TransactionBehavior<Rerunnable, Result<string>>.MaxAttempts);
        _unitOfWork.Log.Should().NotContain("commit");
    }

    [Fact]
    public async Task A_command_that_must_not_be_rerun_conflicts_on_the_first_loss()
    {
        _unitOfWork.SaveFailures.Enqueue(new StaleWriteException());

        var result = await RunAsync(new OneShot());

        result.Failure.Should().BeEquivalentTo(new { Kind = FailureKind.Conflict, Code = "concurrency_conflict" });
        _handled.Should().Be(1);
        _unitOfWork.Log.Should().Equal("begin", "handle", "save", "rollback", "discard");
    }

    [Fact]
    public async Task Other_failures_such_as_a_deadlock_roll_back_and_propagate_to_the_host()
    {
        _unitOfWork.SaveFailures.Enqueue(new DeadlockException());

        var run = () => RunAsync(new Rerunnable());

        await run.Should().ThrowAsync<DeadlockException>();
        _handled.Should().Be(1);
        _unitOfWork.Log.Should().Equal("begin", "handle", "save", "rollback");
    }
}
