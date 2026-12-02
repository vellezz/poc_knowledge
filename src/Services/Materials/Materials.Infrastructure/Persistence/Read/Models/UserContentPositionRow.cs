using Materials.Domain.Codes;

namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class UserContentPositionRow
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid ContentId { get; set; }
    public LanguageCode Language { get; set; }
    public int Position { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
