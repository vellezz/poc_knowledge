using Materials.Domain.Common;
using Materials.Domain.ContentVersions;

namespace Materials.Domain.Contents;

public sealed record ContentUsage(IReadOnlyCollection<Guid> CheckingQuizIds, IReadOnlyCollection<Guid> LiveCourseIds)
{
    public static IReadOnlyList<VersionState> LiveCourseStates { get; } =
        [VersionState.Draft, VersionState.InReview, VersionState.Approved, VersionState.Published];

    public const ReferenceKind CheckingKind = ReferenceKind.Quiz;

    public const ReferenceRole CheckingRole = ReferenceRole.Checks;

    public const VersionState IgnoredVersionState = VersionState.Withdrawn;
}
