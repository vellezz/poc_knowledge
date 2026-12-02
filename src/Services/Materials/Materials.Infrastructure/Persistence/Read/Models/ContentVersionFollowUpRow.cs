using Materials.Domain.Common;

namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class ContentVersionFollowUpRow
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public int Order { get; set; }
    public ReferenceKind Kind { get; set; }
    public Guid ExternalId { get; set; }
    public string? Label { get; set; }
    public ReferenceRole Role { get; set; }
    public bool RequiredForCompletion { get; set; }

    public ContentVersionRow Version { get; set; } = null!;
}
