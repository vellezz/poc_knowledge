using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Dictionaries;

public sealed record ListPersons(string? Language, string? Cursor, int? Limit) : IRequest<Result<Page<PersonDto>>>;
