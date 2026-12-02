using System.Collections.Concurrent;
using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.IntegrationTests.Messaging;

public sealed class SearchProbe : IPipelineBehavior<RefreshSearchDocumentCommand, Result>
{
    private readonly ConcurrentQueue<(Guid ContentId, bool Failed)> _attempts = new();
    private readonly SemaphoreSlim _signal = new(0);

    public int Attempts(Guid contentId) => _attempts.Count(a => a.ContentId == contentId);

    public int Failures(Guid contentId) => _attempts.Count(a => a.ContentId == contentId && a.Failed);

    public async Task<Result> Handle(RefreshSearchDocumentCommand request, RequestHandlerDelegate<Result> next, CancellationToken cancellationToken)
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
