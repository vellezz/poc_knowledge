using System.ComponentModel.DataAnnotations;

namespace Fizjo.Bff;

public sealed class MaterialsServiceOptions
{
    [Required]
    public Uri? BaseAddress { get; set; }
}
