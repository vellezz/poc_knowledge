using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record ListTerms(string? Language, string? Cursor, int? Limit) : IRequest<Result<Page<TermDto>>>;
