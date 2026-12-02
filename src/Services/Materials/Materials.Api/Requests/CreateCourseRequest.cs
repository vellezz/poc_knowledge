using System.ComponentModel.DataAnnotations;

namespace Materials.Api.Requests;

/// <summary>Ciało tworzenia kursu.</summary>
/// <param name="Slug">Slug kursu.</param>
public sealed record CreateCourseRequest([property: Required] string? Slug);
