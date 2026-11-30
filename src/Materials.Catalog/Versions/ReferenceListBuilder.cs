using Materials.Catalog.Conversion;
using Materials.Catalog.Entities;
using Materials.Markup;

namespace Materials.Catalog.Versions;

internal static class ReferenceDefaults
{
    /// <summary>Domyślna rola odwołania zewnętrznego: quiz sprawdza, reszta proponuje.</summary>
    public static ReferenceRole RoleFor(ReferenceKind kind) => kind == ReferenceKind.Quiz ? ReferenceRole.Checks : ReferenceRole.Suggests;

    public static bool IsExternal(ReferenceKind kind) => kind is ReferenceKind.Quiz or ReferenceKind.Exercise or ReferenceKind.Test or ReferenceKind.Tool;
}

/// <summary>
/// Spis odwołań wersji, liczony w całości przy każdym zapisie: odwołania z treści (bez <c>cite</c>, które dotyczy
/// tylko bibliografii) z miejscem <c>body</c> oraz pozycje „co dalej” z miejscem <c>follow_up</c>.
/// Quiz z <paramref name="requiredQuizIds"/> jest wymagany do ukończenia we wszystkich swoich wierszach.
/// </summary>
internal static class ReferenceListBuilder
{
    private const string CiteKind = "cite";

    public static List<ContentVersionReference> Build(
        IReadOnlyList<MarkupReference> body, IReadOnlyList<FollowUpData> followUps, IReadOnlySet<Guid> requiredQuizIds)
    {
        var result = new List<ContentVersionReference>();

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
                result.Add(new ContentVersionReference { Kind = kind, Code = reference.Code, Placement = ReferencePlacement.Body });
            }
        }

        foreach (var followUp in followUps)
        {
            result.Add(External(followUp.Kind, followUp.ExternalId, ReferencePlacement.FollowUp, followUp.Role, requiredQuizIds));
        }

        return result;
    }

    private static ContentVersionReference External(
        ReferenceKind kind, Guid externalId, ReferencePlacement placement, ReferenceRole role, IReadOnlySet<Guid> requiredQuizIds) => new()
    {
        Kind = kind,
        ExternalId = externalId,
        Placement = placement,
        Role = role,
        RequiredForCompletion = kind == ReferenceKind.Quiz && requiredQuizIds.Contains(externalId),
    };
}
