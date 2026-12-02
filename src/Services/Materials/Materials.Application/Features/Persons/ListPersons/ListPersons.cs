using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Persons.ListPersons;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record ListPersons(string? Language, string? Cursor, int? Limit) : IRequest<Result<Page<DictionariesPersonDto>>>;
