using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.Markup;

namespace Materials.Domain.ContentVersions;

internal static class ReferenceList
{
    private const string CiteKind = "cite";

    public static List<VersionReference> Build(
        IReadOnlyList<MarkupReference> body, IReadOnlyList<FollowUpEntry> followUps, IReadOnlySet<Guid> requiredQuizIds)
    {
        var result = new List<VersionReference>();

        foreach (var reference in body.Where(r => r.Kind != CiteKind))
        {
            var kind = EnumText.Parse<ReferenceKind>(reference.Kind);
            if (ReferenceDefaults.IsExternal(kind))
            {
                ExternalId.TryParse(reference.Code, out var externalId);
                result.Add(External(kind, externalId, ReferencePlacement.Body, ReferenceDefaults.RoleFor(kind), requiredQuizIds));
            }
            else
            {
                result.Add(VersionReference.Internal(kind, reference.Code));
            }
        }

        foreach (var followUp in followUps)
        {
            result.Add(External(followUp.Kind, followUp.ExternalId, ReferencePlacement.FollowUp, followUp.Role, requiredQuizIds));
        }

        return result;
    }

    private static VersionReference External(
        ReferenceKind kind, Guid externalId, ReferencePlacement placement, ReferenceRole role, IReadOnlySet<Guid> requiredQuizIds)
        => VersionReference.External(kind, externalId, placement, role, kind == ReferenceKind.Quiz && requiredQuizIds.Contains(externalId));
}
