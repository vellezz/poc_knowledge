using System.ComponentModel.DataAnnotations;

namespace Materials.Application.Features.Tags;

public sealed record TagInput([property: Required] string? Name);
