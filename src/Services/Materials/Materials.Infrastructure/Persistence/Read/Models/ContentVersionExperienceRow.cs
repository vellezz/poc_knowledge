using Materials.Domain.Codes;

namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class ContentVersionExperienceRow
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public ExperienceCode ExperienceCode { get; set; }
}
