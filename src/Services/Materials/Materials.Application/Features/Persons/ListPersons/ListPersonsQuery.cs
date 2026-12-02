using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Persons.ListPersons;

public sealed record ListPersonsQuery(string? Language, string? Cursor, int? Limit) : IRequest<Result<Page<DictionariesPersonDto>>>;
