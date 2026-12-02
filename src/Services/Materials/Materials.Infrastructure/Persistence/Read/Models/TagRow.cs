using Materials.Domain.Codes;

namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class TagRow
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public LanguageCode Language { get; set; }
    public string Name { get; set; } = string.Empty;
}
