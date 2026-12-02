using Materials.Domain.Common;

namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class ContentVersionPersonRow
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public string PersonCode { get; set; } = string.Empty;
    public PersonRole Role { get; set; }
    public int Order { get; set; }

    public ContentVersionRow Version { get; set; } = null!;
}
