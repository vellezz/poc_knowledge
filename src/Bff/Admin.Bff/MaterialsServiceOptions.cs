using System.ComponentModel.DataAnnotations;

namespace Admin.Bff;

public sealed class MaterialsServiceOptions
{
    [Required]
    public Uri? BaseAddress { get; set; }
}
