using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using MediatR;

namespace Materials.Application.Features.Dictionaries;

public sealed record ListPersons(string? Language, string? Cursor, int? Limit) : IRequest<Result<Page<PersonDto>>>;
