using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Domain.ContentVersions;

public static class ReferenceDefaults
{
    /// <summary>Rodzaje, które mogą stać na liście „co dalej”.</summary>
    public static IReadOnlyList<ReferenceKind> FollowUpKinds { get; } = [ReferenceKind.Quiz, ReferenceKind.Exercise, ReferenceKind.Test, ReferenceKind.Tool];

    /// <summary>Domyślna rola odwołania zewnętrznego: quiz sprawdza, reszta proponuje.</summary>
    public static ReferenceRole RoleFor(ReferenceKind kind) => kind == ReferenceKind.Quiz ? ReferenceRole.Checks : ReferenceRole.Suggests;

    public static bool IsExternal(ReferenceKind kind) => kind is ReferenceKind.Quiz or ReferenceKind.Exercise or ReferenceKind.Test or ReferenceKind.Tool;
}
