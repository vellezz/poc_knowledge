using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Domain.ContentVersions;

/// <summary>Pozycja listy „co dalej” wersji materiału, na pozycji <see cref="Order"/>.</summary>
public sealed class VersionFollowUp
{
    private VersionFollowUp()
    {
    }

    internal VersionFollowUp(FollowUpEntry entry, int order)
    {
        Order = order;
        Kind = entry.Kind;
        ExternalId = entry.ExternalId;
        Label = entry.Label;
        Role = entry.Role;
        RequiredForCompletion = entry.RequiredForCompletion;
    }

    public int Order { get; private set; }

    public ReferenceKind Kind { get; private set; }

    public Guid ExternalId { get; private set; }

    public string? Label { get; private set; }

    public ReferenceRole Role { get; private set; }

    public bool RequiredForCompletion { get; private set; }
}
