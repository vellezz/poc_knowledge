using System.ComponentModel.DataAnnotations;

namespace Materials.Api.Controllers.Editorial;

/// <summary>Ciało tworzenia wersji kursu.</summary>
/// <param name="Language">Kod języka wersji.</param>
/// <param name="FromVersionId">Wersja, którą kopiuje nowa wersja (opcjonalnie).</param>
public sealed record CreateCourseVersionRequest([property: Required] string? Language, Guid? FromVersionId);
