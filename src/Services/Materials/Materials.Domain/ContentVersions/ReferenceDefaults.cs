using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Domain.ContentVersions;

public static class ReferenceDefaults
{
    public static IReadOnlyList<ReferenceKind> FollowUpKinds { get; } = [ReferenceKind.Quiz, ReferenceKind.Exercise, ReferenceKind.Test, ReferenceKind.Tool];

    public static ReferenceRole RoleFor(ReferenceKind kind) => kind == ReferenceKind.Quiz ? ReferenceRole.Checks : ReferenceRole.Suggests;
}
