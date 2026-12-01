using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Infrastructure.Persistence.ReadModel;

public class ContentVersionFollowUp
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public int Order { get; set; }
    public ReferenceKind Kind { get; set; }
    public Guid ExternalId { get; set; }
    public string? Label { get; set; }
    public ReferenceRole Role { get; set; }
    public bool RequiredForCompletion { get; set; }

    public ContentVersion Version { get; set; } = null!;
}
