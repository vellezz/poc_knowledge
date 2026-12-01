using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Dictionaries;

public sealed record GetTag(string Code, string Language) : IRequest<Result<TagDto>>;
