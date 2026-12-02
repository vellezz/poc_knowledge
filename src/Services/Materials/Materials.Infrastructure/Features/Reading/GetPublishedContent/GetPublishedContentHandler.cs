using Materials.Application.Features.Reading;
using Materials.Domain.BuildingBlocks;
using MediatR;
using GetPublishedContentQuery = Materials.Application.Features.Reading.GetPublishedContent.GetPublishedContent;

namespace Materials.Infrastructure.Features.Reading.GetPublishedContent;

internal sealed class GetPublishedContentHandler(ReaderDictionary dictionary, ContentDetailReader details)
    : IRequestHandler<GetPublishedContentQuery, Result<ReadingContentDetail>>
{
    public async Task<Result<ReadingContentDetail>> Handle(GetPublishedContentQuery query, CancellationToken cancellationToken)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (await details.FindAsync(reader, query.Slug, cancellationToken) is not { } row) return Failure.NotFound($"Materiał '{query.Slug}' nie istnieje.");
        return (await details.DetailAsync(row, reader.Language, cancellationToken)).Detail;
    }
}
