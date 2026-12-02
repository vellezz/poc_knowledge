namespace Materials.Infrastructure.Persistence.Write.Records;

/// <summary>Najdalsza pozycja czytania materiału w danym języku (D9): długość tekstu różni się między językami.</summary>
internal sealed class UserContentPosition
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid ContentId { get; set; }
    public string Language { get; set; } = string.Empty;
    public int Position { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
