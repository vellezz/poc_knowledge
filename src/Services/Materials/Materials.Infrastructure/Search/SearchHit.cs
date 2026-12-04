using Materials.Application.Features;
using Materials.Application.Features.Search;

namespace Materials.Infrastructure.Search;

public sealed record SearchHit(Guid Id, SubjectKind Kind, string Slug, string Title, string? Snippet);
