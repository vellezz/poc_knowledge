using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Tests;

/// <summary>
/// Potok komend bez bazy: granica transakcji, zapis tylko po sukcesie handlera, ponowienie komendy wykonywalnej od nowa
/// po przegranej współbieżności i konflikt, gdy ponowić nie wolno albo próby się skończyły.
/// </summary>
public class TransactionBehaviorTests
{
    private sealed record Rerunnable : ICommand<string>, IRerunnableCommand;

    private sealed record OneShot : ICommand<string>;

    private sealed class StaleWrite : Exception;

    private sealed class DuplicateKey : Exception;

    private sealed class Deadlock : Exception;

    private sealed class Errors : IPersistenceErrors
    {
        public bool IsConcurrencyLoss(Exception exception) => exception is DuplicateKey or Deadlock;

        public bool IsStaleWrite(Exception exception) => exception is StaleWrite;

        public bool IsUniqueViolation(Exception exception) => exception is DuplicateKey;

        public bool IsUniqueViolation(Exception exception, UniqueRule rule) => throw new NotSupportedException();
    }

    private sealed class UnitOfWork : IUnitOfWork
    {
        public List<string> Log { get; } = [];

        /// <summary>Wyjątki kolejnych zapisów; po wyczerpaniu zapis się udaje.</summary>
        public Queue<Exception> SaveFailures { get; } = new();

        public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct)
        {
            Log.Add("begin");
            return Task.FromResult<IUnitOfWorkTransaction>(new Transaction(Log));
        }

        public Task SaveChangesAsync(CancellationToken ct)
        {
            Log.Add("save");
            return SaveFailures.TryDequeue(out var failure) ? throw failure : Task.CompletedTask;
        }

        public void DiscardChanges() => Log.Add("discard");

        private sealed class Transaction(List<string> log) : IUnitOfWorkTransaction
        {
            private bool _committed;

            public Task CommitAsync(CancellationToken ct)
            {
                _committed = true;
                log.Add("commit");
                return Task.CompletedTask;
            }

            public ValueTask DisposeAsync()
            {
                if (!_committed)
                {
                    log.Add("rollback");
                }

                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class Behavior<TRequest>(IUnitOfWork unitOfWork) : TransactionBehavior<TRequest, Result<string>>(unitOfWork, new Errors())
        where TRequest : ICommand
    {
        protected override Failure ConcurrencyConflict(TRequest request) => Failure.Conflict("concurrency_conflict", "Przegrana.");
    }

    private readonly UnitOfWork _unitOfWork = new();
    private int _handled;

    private Task<Result<string>> RunAsync<TRequest>(TRequest request, Func<Result<string>>? handler = null)
        where TRequest : ICommand
        => new Behavior<TRequest>(_unitOfWork).Handle(request, _ =>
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
        _unitOfWork.SaveFailures.Enqueue(staleWrite ? new StaleWrite() : new DuplicateKey());

        var result = await RunAsync(new Rerunnable());

        result.Value.Should().Be("ok");
        _unitOfWork.Log.Should().Equal("begin", "handle", "save", "rollback", "discard", "begin", "handle", "save", "commit");
    }

    [Fact]
    public async Task The_second_run_may_be_refused_by_the_rules()
    {
        _unitOfWork.SaveFailures.Enqueue(new StaleWrite());

        var result = await RunAsync(new Rerunnable(), () => _handled == 1 ? "ok" : Failure.Conflict("invalid_transition", "Już nie."));

        result.Failure!.Code.Should().Be("invalid_transition");
        _unitOfWork.Log.Should().NotContain("commit");
    }

    [Fact]
    public async Task Attempts_are_bounded_and_end_in_a_concurrency_conflict()
    {
        for (var i = 0; i < 10; i++)
        {
            _unitOfWork.SaveFailures.Enqueue(new StaleWrite());
        }

        var result = await RunAsync(new Rerunnable());

        result.Failure!.Code.Should().Be("concurrency_conflict");
        _handled.Should().Be(TransactionBehavior<Rerunnable, Result<string>>.MaxAttempts);
        _unitOfWork.Log.Should().NotContain("commit");
    }

    [Fact]
    public async Task A_command_that_must_not_be_rerun_conflicts_on_the_first_loss()
    {
        _unitOfWork.SaveFailures.Enqueue(new StaleWrite());

        var result = await RunAsync(new OneShot());

        result.Failure!.Kind.Should().Be(FailureKind.Conflict);
        result.Failure.Code.Should().Be("concurrency_conflict");
        _handled.Should().Be(1);
        _unitOfWork.Log.Should().Equal("begin", "handle", "save", "rollback", "discard");
    }

    [Fact]
    public async Task Other_failures_such_as_a_deadlock_roll_back_and_propagate_to_the_host()
    {
        _unitOfWork.SaveFailures.Enqueue(new Deadlock());

        var run = () => RunAsync(new Rerunnable());

        await run.Should().ThrowAsync<Deadlock>();
        _handled.Should().Be(1);
        _unitOfWork.Log.Should().Equal("begin", "handle", "save", "rollback");
    }

    [Fact]
    public void A_deferred_result_value_is_read_once_and_only_when_asked_for()
    {
        var reads = 0;
        Result<int> done = 1;

        var deferred = done.MapOnRead(value => value + ++reads);

        reads.Should().Be(0, "wartość powstaje dopiero przy odczycie — po zapisie komendy");
        (deferred.Value, deferred.Value, reads).Should().Be((2, 2, 1));
        Result<int>.Fail(Failure.NotFound("Nie ma.")).MapOnRead(value => value + ++reads).Failure!.Kind.Should().Be(FailureKind.NotFound);
    }
}
