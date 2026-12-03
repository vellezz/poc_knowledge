using System.ComponentModel.DataAnnotations;

namespace Materials.Application.Features.Persons;

public sealed record PersonInput([property: Required] string? Name, string? Title = null, string? Bio = null, string? PhotoMediaCode = null);
