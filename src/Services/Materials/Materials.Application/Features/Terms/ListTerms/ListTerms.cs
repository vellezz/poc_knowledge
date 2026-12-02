using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using MediatR;

namespace Materials.Application.Features.Terms.ListTerms;

public sealed record ListTerms(string? Language, string? Cursor, int? Limit) : IRequest<Result<Page<TermDto>>>;
