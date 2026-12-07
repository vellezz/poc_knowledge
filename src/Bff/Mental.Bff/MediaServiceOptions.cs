using System.ComponentModel.DataAnnotations;

namespace Mental.Bff;

public sealed class MediaServiceOptions
{
    [Required]
    public Uri? BaseAddress { get; set; }
}
