using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Reading;

/// <summary>Wiele materiałów naraz (<c>POST /v1/contents/batch</c>).</summary>
public sealed record GetContentBatch(ReaderContext Reader, IReadOnlyList<Guid>? Ids, IReadOnlyList<string>? Slugs)
    : IRequest<Result<IReadOnlyList<ContentSummary>>>;
