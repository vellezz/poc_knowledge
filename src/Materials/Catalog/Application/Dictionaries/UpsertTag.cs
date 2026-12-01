using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Dictionaries;

public sealed record UpsertTag(string Code, string Language, TagInput Input) : IRequest<Result<Upserted<TagDto>>>;
