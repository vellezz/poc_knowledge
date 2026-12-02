namespace Materials.Infrastructure.Persistence.Read.Models;

/// <summary>Materiał w ulubionych użytkownika (wspólny dla języków).</summary>
public class FavoriteRow
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid ContentId { get; set; }
    public DateTimeOffset AddedAt { get; set; }
}
