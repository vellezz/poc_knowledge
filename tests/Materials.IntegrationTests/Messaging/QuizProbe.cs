using System.Collections.Concurrent;
using Materials.Application.Features.Library.Quizzes.RecordQuizCompletion;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.IntegrationTests.Messaging;

public sealed class QuizProbe : IPipelineBehavior<RecordQuizCompletionCommand, Result>
{
    private readonly ConcurrentQueue<RecordQuizCompletionCommand> _finished = new();
    private readonly SemaphoreSlim _signal = new(0);

    public Func<RecordQuizCompletionCommand, bool>? Fail { get; set; }

    private readonly ConcurrentDictionary<Guid, Gate> _gates = new();

    public int Finished(Guid quizId) => _finished.Count(r => r.QuizId == quizId);

    public Gate GateFor(Guid quizId, int count) => _gates[quizId] = new Gate(count);

    public async Task<Result> Handle(RecordQuizCompletionCommand request, RequestHandlerDelegate<Result> next, CancellationToken cancellationToken)
    {
        try
        {
            if (_gates.TryGetValue(request.QuizId, out var gate))
                await gate.EnterAsync(cancellationToken);
            if (Fail?.Invoke(request) == true)
                throw new InvalidOperationException("Sonda: symulowany błąd techniczny.");
            return await next();
        }
        finally
        {
            _finished.Enqueue(request);
            _signal.Release();
        }
    }

    public async Task WaitForAsync(Guid quizId, int count, TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (Finished(quizId) < count)
        {
            var remaining = deadline - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero || !await _signal.WaitAsync(remaining, TestContext.Current.CancellationToken))
                throw new TimeoutException($"Komenda dla quizu {quizId} zakończyła się {Finished(quizId)} razy, oczekiwano {count} (limit {timeout}).");
        }
    }

    public sealed class Gate(int count)
    {
        private readonly TaskCompletionSource _open = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _entered;

        public int Entered => Volatile.Read(ref _entered);

        public bool Opened => _open.Task.IsCompletedSuccessfully;

        public async Task EnterAsync(CancellationToken ct)
        {
            if (Interlocked.Increment(ref _entered) >= count)
                _open.TrySetResult();
            try
            {
                await _open.Task.WaitAsync(TimeSpan.FromSeconds(60), ct);
            }
            catch (TimeoutException)
            {
            }
        }
    }
}