using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using MediatR;

namespace Materials.Application.Features.Persons.ListPersons;

public sealed record ListPersons(string? Language, string? Cursor, int? Limit) : IRequest<Result<Page<PersonDto>>>;
