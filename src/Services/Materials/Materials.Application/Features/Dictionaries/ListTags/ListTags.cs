using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using MediatR;

namespace Materials.Application.Features.Dictionaries;

public sealed record ListTags(string? Language, string? Cursor, int? Limit) : IRequest<Result<Page<TagDto>>>;
