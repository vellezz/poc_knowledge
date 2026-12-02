using Materials.Domain.BuildingBlocks;

namespace Materials.Api.Controllers.Editorial;

/// <summary>Ciało tworzenia kursu.</summary>
/// <param name="Slug">Slug kursu.</param>
public sealed record CreateCourseRequest([property: ContractRequired] string? Slug);
