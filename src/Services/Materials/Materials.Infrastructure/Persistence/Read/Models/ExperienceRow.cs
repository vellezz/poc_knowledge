namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class ExperienceRow
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}
