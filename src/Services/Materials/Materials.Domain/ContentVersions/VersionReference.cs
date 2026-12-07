using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Domain.ContentVersions;

public sealed class VersionReference
{
    private VersionReference()
    {
    }

    private VersionReference(ReferenceKind kind, Guid? externalId, string? code, ReferencePlacement placement, ReferenceRole? role, bool requiredForCompletion)
    {
        Kind = kind;
        ExternalId = externalId;
        Code = code;
        Placement = placement;
        Role = role;
        RequiredForCompletion = requiredForCompletion;
    }

    public ReferenceKind Kind { get; private set; }

    public Guid? ExternalId { get; private set; }

    public string? Code { get; private set; }

    public ReferencePlacement Placement { get; private set; }

    public ReferenceRole? Role { get; private set; }

    public bool RequiredForCompletion { get; private set; }

    internal static VersionReference External(ReferenceKind kind, Guid externalId, ReferencePlacement placement, ReferenceRole role, bool requiredForCompletion)
        => new(kind, externalId, null, placement, role, requiredForCompletion);

    internal static VersionReference Internal(ReferenceKind kind, string code)
        => new(kind, null, code, ReferencePlacement.Body, null, false);

    internal static VersionReference ToContent(Guid contentId)
        => new(ReferenceKind.Content, contentId, null, ReferencePlacement.Body, null, false);

    internal VersionReference Copy() => new(Kind, ExternalId, Code, Placement, Role, RequiredForCompletion);
}
