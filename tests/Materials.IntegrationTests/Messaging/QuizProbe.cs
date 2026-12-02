using System.Collections.Concurrent;
using Materials.Application.Library.Features.Quizzes.RecordQuizCompletion;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.IntegrationTests.Messaging;

/// <summary>
/// Sonda w potoku MediatR komendy <see cref="RecordQuizCompletion"/> hosta z brokerem: liczy wywołania, sygnalizuje
/// zakończenie każdego (sukces, porażka, wyjątek) i na żądanie testu symuluje błąd techniczny (wyjątek przed handlerem).
/// </summary>
public sealed class QuizProbe : IPipelineBehavior<RecordQuizCompletion, Result>
{
    private readonly ConcurrentQueue<RecordQuizCompletion> _finished = new();
    private readonly SemaphoreSlim _signal = new(0);

    /// <summary>Zwraca <c>true</c> dla komend, które mają zakończyć się wyjątkiem (błąd techniczny).</summary>
    public Func<RecordQuizCompletion, bool>? Fail { get; set; }

    private readonly ConcurrentDictionary<Guid, Gate> _gates = new();

    public int Finished(Guid quizId) => _finished.Count(r => r.QuizId == quizId);

    /// <summary>
    /// Wstrzymuje komendy dla quizu przed handlerem, aż wejdzie ich <paramref name="count"/>; potem puszcza wszystkie naraz
    /// (handlery biegną równolegle). Zwraca bramkę, która mówi, ile komend było w środku jednocześnie.
    /// </summary>
    public Gate GateFor(Guid quizId, int count) => _gates[quizId] = new Gate(count);

    public async Task<Result> Handle(RecordQuizCompletion request, RequestHandlerDelegate<Result> next, CancellationToken cancellationToken)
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

    /// <summary>Czeka, aż komenda dla quizu zakończy się co najmniej <paramref name="count"/> razy.</summary>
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

    /// <summary>Bramka: puszcza, gdy weszło <c>count</c> komend (najwyżej 60 s czekania, potem puszcza i tak).</summary>
    public sealed class Gate(int count)
    {
        private readonly TaskCompletionSource _open = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _entered;

        /// <summary>Ile komend czekało w bramce naraz w chwili jej otwarcia.</summary>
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
                // Bramka nie zebrała kompletu (np. konsument nie przetwarza równolegle) — test to wykryje po Opened.
            }
        }
    }
}