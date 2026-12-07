using System.ComponentModel.DataAnnotations;

namespace Fizjo.Bff;

public sealed class MediaServiceOptions
{
    [Required]
    public Uri? BaseAddress { get; set; }
}
