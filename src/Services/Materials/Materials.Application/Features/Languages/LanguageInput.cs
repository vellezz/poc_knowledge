using System.ComponentModel.DataAnnotations;

namespace Materials.Application.Features.Languages;

public sealed record LanguageInput([property: Required] string? Name, [property: Required] string? Collation);
