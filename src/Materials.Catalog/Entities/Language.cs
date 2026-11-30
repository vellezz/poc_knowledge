namespace Materials.Catalog.Entities;

public class Language
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Collation { get; set; } = string.Empty;
}
