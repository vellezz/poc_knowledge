using Media.Application.Ports;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record LookupMediaQuery(IReadOnlyList<string>? Codes) : IRequest<Result<LookupResult>>;

public sealed record LookupResult(IReadOnlyList<MediaSummary> Found, IReadOnlyList<string> Missing);

internal sealed class LookupMediaHandler(IMediaFileRepository files) : IRequestHandler<LookupMediaQuery, Result<LookupResult>>
{
    public async Task<Result<LookupResult>> Handle(LookupMediaQuery query, CancellationToken cancellationToken)
    {
        if (!MediaCodeList.Create(query.Codes).TryGetValue(out var codes, out var invalid)) return invalid;
        var found = await files.FindManyAsync(codes.WellFormed, cancellationToken);
        return new LookupResult(found.Select(MediaSummary.Of).ToList(), codes.MissingFrom(found));
    }
}
