using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Terms.ListTerms;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record ListTerms(string? Language, string? Cursor, int? Limit) : IRequest<Result<Page<DictionariesTermDto>>>;
