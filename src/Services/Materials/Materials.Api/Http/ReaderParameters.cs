using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Http;

public sealed class ReaderParameters
{
    [FromQuery(Name = "experience")]
    [Required]
    public string? Experience { get; init; }

    [FromQuery(Name = "language")]
    [Required]
    public string? Language { get; init; }
}
