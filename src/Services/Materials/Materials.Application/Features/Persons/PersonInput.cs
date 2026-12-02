using System.ComponentModel.DataAnnotations;

namespace Materials.Application.Features.Persons;

public sealed record PersonInput([property: Required] string? Name, string? Title, string? Bio, string? PhotoMediaCode);
