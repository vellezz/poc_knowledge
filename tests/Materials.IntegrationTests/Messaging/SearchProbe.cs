using System.Collections.Concurrent;
using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.IntegrationTests.Messaging;

public sealed class SearchProbe : IPipelineBehavior<RefreshSearchDocumentCommand, Result>
{
    private readonly ConcurrentQueue<(Guid SubjectId, bool Failed)> _attempts = new();
    private readonly SemaphoreSlim _signal = new(0);

    public int Attempts(Guid subjectId) => _attempts.Count(a => a.SubjectId == subjectId);

    public int Failures(Guid subjectId) => _attempts.Count(a => a.SubjectId == subjectId && a.Failed);

    public async Task<Result> Handle(RefreshSearchDocumentCommand request, RequestHandlerDelegate<Result> next, CancellationToken cancellationToken)
    {
        try
        {
            var result = await next(cancellationToken);
            Record(request.SubjectId, failed: false);
            return result;
        }
        catch
        {
            Record(request.SubjectId, failed: true);
            throw;
        }
    }

    public async Task WaitForAsync(Guid subjectId, int attempts, TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (Attempts(subjectId) < attempts)
        {
            var remaining = deadline - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero || !await _signal.WaitAsync(remaining, TestContext.Current.CancellationToken))
                throw new TimeoutException($"Odświeżenie dokumentu {subjectId}: {Attempts(subjectId)} prób, oczekiwano {attempts} (limit {timeout}).");
        }
    }

    private void Record(Guid subjectId, bool failed)
    {
        _attempts.Enqueue((subjectId, failed));
        _signal.Release();
    }
}
