using System.ComponentModel.DataAnnotations;

namespace Materials.Application.Features.Terms;

public sealed record TermInput([property: Required] string? Name, [property: Required] string? Definition);
