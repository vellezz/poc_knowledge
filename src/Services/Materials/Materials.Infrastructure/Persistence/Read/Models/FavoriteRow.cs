namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class FavoriteRow
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid ContentId { get; set; }
    public DateTimeOffset AddedAt { get; set; }
}
