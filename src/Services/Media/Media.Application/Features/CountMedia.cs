using Media.Application.Ports;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record CountMediaQuery(MediaSearch Search) : IRequest<Result<MediaCounts>>;

internal sealed class CountMediaHandler(IMediaFileRepository files) : IRequestHandler<CountMediaQuery, Result<MediaCounts>>
{
    public async Task<Result<MediaCounts>> Handle(CountMediaQuery query, CancellationToken cancellationToken)
    {
        if (!query.Search.ToFilter().TryGetValue(out var filter, out var invalid)) return invalid;
        return await files.CountAsync(filter, cancellationToken);
    }
}
