using System.Collections.Concurrent;
using Materials.Application.Features.Search.RefreshSearchDocument;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.IntegrationTests.Messaging;

/// <summary>Sonda w potoku komendy <see cref="RefreshSearchDocument"/> Workera: liczy próby i nieudane próby (wyjątek) na materiał.</summary>
public sealed class SearchProbe : IPipelineBehavior<RefreshSearchDocument, Result>
{
    private readonly ConcurrentQueue<(Guid ContentId, bool Failed)> _attempts = new();

    public int Attempts(Guid contentId) => _attempts.Count(a => a.ContentId == contentId);

    public int Failures(Guid contentId) => _attempts.Count(a => a.ContentId == contentId && a.Failed);

    public async Task<Result> Handle(RefreshSearchDocument request, RequestHandlerDelegate<Result> next, CancellationToken cancellationToken)
    {
        try
        {
            var result = await next(cancellationToken);
            _attempts.Enqueue((request.ContentId, false));
            return result;
        }
        catch
        {
            _attempts.Enqueue((request.ContentId, true));
            throw;
        }
    }
}
