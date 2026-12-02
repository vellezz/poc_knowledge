using Materials.Domain.Common;

namespace Materials.Infrastructure.Persistence.Catalog.ReadModel;

public class ContentVersionReference
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public ReferenceKind Kind { get; set; }
    public Guid? ExternalId { get; set; }
    public string? Code { get; set; }
    public ReferencePlacement Placement { get; set; }
    public ReferenceRole? Role { get; set; }
    public bool RequiredForCompletion { get; set; }

    public ContentVersion Version { get; set; } = null!;
}
