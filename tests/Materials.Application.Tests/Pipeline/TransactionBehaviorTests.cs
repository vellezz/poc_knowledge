using Materials.Application;
using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.Tests.Fakes;
using Materials.Domain.BuildingBlocks;
using Microsoft.Extensions.DependencyInjection;
using Polly;

namespace Materials.Application.Tests.Pipeline;

public class TransactionBehaviorTests
{
    private sealed record Command : ICommand<Result<string>>;

    private static readonly ResiliencePipeline Rerun = new ServiceCollection()
        .AddLogging()
        .AddApplication()
        .BuildServiceProvider()
        .GetRequiredKeyedService<ResiliencePipeline>(LostRaceRerun.PipelineKey);

    private readonly FakeUnitOfWork _unitOfWork = new();
    private int _handled;

    private static ConcurrencyConflictException LostRace() => new(new InvalidOperationException("Wiersz zmienił się od odczytu."));

    private Task<Result<string>> RunAsync(Func<Result<string>>? handler = null)
        => new TransactionBehavior<Command, Result<string>>(_unitOfWork, Rerun).Handle(new Command(), _ =>
        {
            _handled++;
            _unitOfWork.Log.Add("handle");
            return Task.FromResult(handler?.Invoke() ?? "ok");
        }, TestContext.Current.CancellationToken);

    [Fact]
    public async Task A_successful_command_is_handled_saved_and_committed_inside_one_transaction()
    {
        var result = await RunAsync();

        result.Ok().Should().Be("ok");
        _unitOfWork.Log.Should().Equal("begin", "handle", "save", "commit");
    }

    [Fact]
    public async Task A_refused_command_saves_nothing_and_rolls_back()
    {
        var result = await RunAsync(() => Failure.NotFound("Nie ma."));

        result.Failure!.Kind.Should().Be(FailureKind.NotFound);
        _unitOfWork.Log.Should().Equal("begin", "handle", "discard", "rollback");
    }

    [Fact]
    public async Task A_command_that_lost_a_race_is_handled_again_on_fresh_state()
    {
        _unitOfWork.SaveFailures.Enqueue(LostRace());

        var result = await RunAsync();

        result.Ok().Should().Be("ok");
        _unitOfWork.Log.Should().Equal("begin", "handle", "save", "rollback", "discard", "begin", "handle", "save", "commit");
    }

    [Fact]
    public async Task The_second_run_may_be_refused_by_the_rules()
    {
        _unitOfWork.SaveFailures.Enqueue(LostRace());

        var result = await RunAsync(() => _handled == 1 ? "ok" : Failure.Conflict("invalid_transition", "Już nie."));

        result.Failure!.Code.Should().Be("invalid_transition");
        _unitOfWork.Log.Should().NotContain("commit");
    }

    [Fact]
    public async Task Attempts_are_bounded_and_end_in_a_concurrency_conflict()
    {
        for (var i = 0; i < 10; i++)
        {
            _unitOfWork.SaveFailures.Enqueue(LostRace());
        }

        var result = await RunAsync();

        result.Failure.Should().BeEquivalentTo(new { Kind = FailureKind.Conflict, Code = "concurrency_conflict" });
        _handled.Should().Be(LostRaceRerun.MaxAttempts);
        _unitOfWork.Log.Should().NotContain("commit");
    }

    [Fact]
    public async Task A_transient_store_fault_reruns_the_whole_unit_of_work_in_a_new_transaction()
    {
        _unitOfWork.SaveFailures.Enqueue(new TransientFaultException());

        var result = await RunAsync();

        result.Ok().Should().Be("ok");
        _unitOfWork.Log.Should().Equal("begin", "handle", "save", "rollback", "begin", "handle", "save", "commit");
    }

    [Fact]
    public async Task Other_failures_roll_back_and_propagate_to_the_host()
    {
        _unitOfWork.SaveFailures.Enqueue(new InvalidOperationException());

        var run = () => RunAsync();

        await run.Should().ThrowAsync<InvalidOperationException>();
        _handled.Should().Be(1);
        _unitOfWork.Log.Should().Equal("begin", "handle", "save", "rollback");
    }

    [Fact]
    public async Task In_a_transaction_opened_by_the_consumer_the_command_only_saves_and_the_owner_commits()
    {
        _unitOfWork.HasActiveTransaction = true;

        (await RunAsync()).Ok().Should().Be("ok");
        (await RunAsync(() => Failure.NotFound("Nie ma."))).Failure!.Code.Should().Be("not_found");

        _unitOfWork.Log.Should().Equal("begin", "handle", "save", "commit", "begin", "handle", "discard", "commit");
    }

    [Fact]
    public async Task In_a_transaction_opened_by_the_consumer_a_lost_race_is_an_exception_so_the_whole_message_is_retried()
    {
        _unitOfWork.HasActiveTransaction = true;
        _unitOfWork.SaveFailures.Enqueue(LostRace());

        var run = () => RunAsync();

        await run.Should().ThrowAsync<ConcurrencyConflictException>();
        _handled.Should().Be(1);
        _unitOfWork.Log.Should().Equal("begin", "handle", "save", "rollback");
    }
}
