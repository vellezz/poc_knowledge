using System.ComponentModel.DataAnnotations;

namespace Materials.Application.Features.Experiences;

public sealed record ExperienceInput([property: Required] string? Name);
