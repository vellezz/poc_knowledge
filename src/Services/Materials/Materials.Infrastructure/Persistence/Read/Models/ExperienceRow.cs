using Materials.Domain.Codes;

namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class ExperienceRow
{
    public Guid Id { get; set; }
    public ExperienceCode Code { get; set; }
    public string Name { get; set; } = string.Empty;
}
