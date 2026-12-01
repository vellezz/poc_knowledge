using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record UpsertTag(string Code, string Language, TagInput Input) : IRequest<Result<Upserted<TagDto>>>;
