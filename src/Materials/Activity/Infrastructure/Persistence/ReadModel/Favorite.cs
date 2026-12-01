namespace Materials.Activity.Infrastructure.Persistence.ReadModel;

/// <summary>Materiał w ulubionych użytkownika. Wspólny dla języków; usunięcie z ulubionych kasuje wiersz.</summary>
public class Favorite
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid ContentId { get; set; }
    public DateTimeOffset AddedAt { get; set; }
}
