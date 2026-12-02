using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Terms.ListTerms;

public sealed record ListTermsQuery(string? Language, string? Cursor, int? Limit) : IRequest<Result<Page<DictionariesTermDto>>>;
