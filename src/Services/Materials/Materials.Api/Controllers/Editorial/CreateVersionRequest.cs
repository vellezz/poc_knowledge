using System.ComponentModel.DataAnnotations;

namespace Materials.Api.Controllers.Editorial;

/// <summary>Ciało tworzenia wersji materiału.</summary>
/// <param name="Language">Kod języka wersji.</param>
/// <param name="FromVersionId">Wersja, której treść kopiuje nowa wersja (opcjonalnie).</param>
public sealed record CreateVersionRequest([property: Required] string? Language, Guid? FromVersionId);
