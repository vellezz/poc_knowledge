using System.Collections.Concurrent;
using Materials.Activity.Application.Features.Completion;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Tests.Integration.Messaging;

/// <summary>
/// Sonda w potoku MediatR komendy <see cref="RecordQuizCompletion"/> hosta z brokerem: liczy wywołania, sygnalizuje
/// zakończenie każdego (sukces, porażka, wyjątek) i na żądanie testu symuluje błąd techniczny (wyjątek przed handlerem).
/// </summary>
public sealed class QuizProbe : IPipelineBehavior<RecordQuizCompletion, Result<Done>>
{
    private readonly ConcurrentQueue<RecordQuizCompletion> _finished = new();
    private readonly SemaphoreSlim _signal = new(0);

    /// <summary>Zwraca <c>true</c> dla komend, które mają zakończyć się wyjątkiem (błąd techniczny).</summary>
    public Func<RecordQuizCompletion, bool>? Fail { get; set; }

    public int Finished(Guid quizId) => _finished.Count(r => r.QuizId == quizId);

    public async Task<Result<Done>> Handle(RecordQuizCompletion request, RequestHandlerDelegate<Result<Done>> next, CancellationToken cancellationToken)
    {
        try
        {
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
}
