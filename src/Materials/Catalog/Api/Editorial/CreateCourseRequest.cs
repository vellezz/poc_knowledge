using Materials.Shared.Domain;

namespace Materials.Catalog.Api.Editorial;

/// <summary>Ciało tworzenia kursu.</summary>
/// <param name="Slug">Slug kursu.</param>
public sealed record CreateCourseRequest([property: ContractRequired] string? Slug);
