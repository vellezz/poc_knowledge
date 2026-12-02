using System.Collections.Concurrent;
using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.IntegrationTests.Messaging;

/// <summary>
/// Sonda w potoku komendy <see cref="RefreshSearchDocument"/> Workera: liczy próby i nieudane próby (wyjątek) na materiał
/// i sygnalizuje zapis każdej próby. Próba jest zapisana dopiero po powrocie handlera, a dokument bywa widoczny w silniku
/// wcześniej — test czeka więc na sondę (<see cref="WaitForAsync"/>), nie na skutek w silniku.
/// </summary>
public sealed class SearchProbe : IPipelineBehavior<RefreshSearchDocument, Result>
{
    private readonly ConcurrentQueue<(Guid ContentId, bool Failed)> _attempts = new();
    private readonly SemaphoreSlim _signal = new(0);

    public int Attempts(Guid contentId) => _attempts.Count(a => a.ContentId == contentId);

    public int Failures(Guid contentId) => _attempts.Count(a => a.ContentId == contentId && a.Failed);

    public async Task<Result> Handle(RefreshSearchDocument request, RequestHandlerDelegate<Result> next, CancellationToken cancellationToken)
    {
        try
        {
            var result = await next(cancellationToken);
            Record(request.ContentId, failed: false);
            return result;
        }
        catch
        {
            Record(request.ContentId, failed: true);
            throw;
        }
    }

    /// <summary>Czeka, aż sonda zapisze dla materiału co najmniej <paramref name="attempts"/> prób (udanych i nieudanych).</summary>
    public async Task WaitForAsync(Guid contentId, int attempts, TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (Attempts(contentId) < attempts)
        {
            var remaining = deadline - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero || !await _signal.WaitAsync(remaining, TestContext.Current.CancellationToken))
                throw new TimeoutException($"Odświeżenie dokumentu {contentId}: {Attempts(contentId)} prób, oczekiwano {attempts} (limit {timeout}).");
        }
    }

    private void Record(Guid contentId, bool failed)
    {
        _attempts.Enqueue((contentId, failed));
        _signal.Release();
    }
}
