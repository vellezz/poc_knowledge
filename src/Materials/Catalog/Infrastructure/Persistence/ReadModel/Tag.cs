namespace Materials.Catalog.Infrastructure.Persistence.ReadModel;

public class Tag
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}
