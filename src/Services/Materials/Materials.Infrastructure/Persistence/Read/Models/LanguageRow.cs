using Materials.Domain.Codes;

namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class LanguageRow
{
    public Guid Id { get; set; }
    public LanguageCode Code { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Collation { get; set; } = string.Empty;
}
