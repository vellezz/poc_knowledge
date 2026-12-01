using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Search;

/// <summary>Podpowiedzi w trakcie pisania (<c>GET /v1/catalog/search/suggest</c>).</summary>
public sealed record SuggestContents(ReaderContext Reader, string? Q) : IRequest<Result<IReadOnlyList<Suggestion>>>;
