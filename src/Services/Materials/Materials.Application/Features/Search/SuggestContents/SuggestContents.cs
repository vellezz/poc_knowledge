using Materials.Application.Features.Reading;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Search.SuggestContents;

/// <summary>Podpowiedzi w trakcie pisania (<c>GET /v1/catalog/search/suggest</c>).</summary>
public sealed record SuggestContents(ReaderContext Reader, string? Q) : IRequest<Result<IReadOnlyList<Suggestion>>>;
