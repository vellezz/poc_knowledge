using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.Markup;
using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Domain.ContentVersions;

/// <summary>
/// Spis odwołań wersji, liczony w całości przy każdym zapisie: odwołania z treści (bez <c>cite</c>, które dotyczy
/// tylko bibliografii) z miejscem <c>body</c> oraz pozycje „co dalej” z miejscem <c>follow_up</c>.
/// Quiz z listy wymaganych jest wymagany do ukończenia we wszystkich swoich wierszach.
/// </summary>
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
                // Procesor treści przepuszcza tylko poprawne kody zewnętrzne.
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
