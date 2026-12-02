using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Tags.ListTags;

public sealed record ListTags(string? Language, string? Cursor, int? Limit) : IRequest<Result<Page<DictionariesTagDto>>>;
