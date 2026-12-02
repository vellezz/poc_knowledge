using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Http;

public sealed class ExperienceParameter
{
    [FromQuery(Name = "experience")]
    [Required]
    public string? Experience { get; init; }
}
