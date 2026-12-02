using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.GetPublishedContent;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>Szczegóły materiału widocznego dla czytelnika; niewidoczny to 404.</summary>
internal sealed class GetPublishedContentHandler(ReaderDictionary dictionary, ContentDetailReader details)
    : IRequestHandler<GetPublishedContent, Result<ContentDetail>>
{
    public async Task<Result<ContentDetail>> Handle(GetPublishedContent query, CancellationToken cancellationToken)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (await details.FindAsync(reader, query.Slug, cancellationToken) is not { } row) return Failure.NotFound($"Materiał '{query.Slug}' nie istnieje.");
        return (await details.DetailAsync(row, reader.Language, cancellationToken)).Detail;
    }
}
