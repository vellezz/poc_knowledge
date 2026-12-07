using System.ComponentModel.DataAnnotations;

namespace Admin.Bff;

public sealed class MediaServiceOptions
{
    [Required]
    public Uri? BaseAddress { get; set; }
}
