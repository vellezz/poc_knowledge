using Materials.Domain.Common;
using Materials.Domain.Markup;

namespace Materials.Domain.ContentVersions;

internal static class ReferenceList
{
    public static List<VersionReference> Build(
        IReadOnlyList<MarkupReference> body, IReadOnlyList<FollowUpEntry> followUps, IReadOnlyList<Guid> requiredQuizIds)
    {
        var required = requiredQuizIds.Concat(followUps.Where(f => f.RequiredForCompletion).Select(f => f.ExternalId)).ToHashSet();
        return
        [
            .. body.Select(reference => reference switch
            {
                { Kind: ReferenceKind.Content, ExternalId: { } contentId } => VersionReference.ToContent(contentId),
                { ExternalId: { } id } => External(reference.Kind, id, ReferencePlacement.Body, ReferenceDefaults.RoleFor(reference.Kind), required),
                { Code: { } code } => VersionReference.Internal(reference.Kind, code),
                _ => throw new ArgumentException($"Odwołanie {reference.Kind} nie ma ani kodu, ani identyfikatora.", nameof(body)),
            }),
            .. followUps.Select(f => External(f.Kind, f.ExternalId, ReferencePlacement.FollowUp, f.Role, required)),
        ];
    }

    private static VersionReference External(
        ReferenceKind kind, Guid externalId, ReferencePlacement placement, ReferenceRole role, IReadOnlySet<Guid> requiredQuizIds)
        => VersionReference.External(kind, externalId, placement, role, kind == ReferenceKind.Quiz && requiredQuizIds.Contains(externalId));
}
