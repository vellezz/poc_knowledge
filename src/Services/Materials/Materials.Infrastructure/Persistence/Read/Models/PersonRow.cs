namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class PersonRow
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Title { get; set; }
    public string? Bio { get; set; }
    public Guid? PhotoMediaId { get; set; }
}
