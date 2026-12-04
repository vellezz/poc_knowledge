using System.ComponentModel.DataAnnotations;

namespace Mental.Bff;

public sealed class MaterialsServiceOptions
{
    [Required]
    public Uri? BaseAddress { get; set; }
}
