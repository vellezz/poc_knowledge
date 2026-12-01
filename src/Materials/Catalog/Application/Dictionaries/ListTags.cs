using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Dictionaries;

public sealed record ListTags(string? Language, string? Cursor, int? Limit) : IRequest<Result<Page<TagDto>>>;
