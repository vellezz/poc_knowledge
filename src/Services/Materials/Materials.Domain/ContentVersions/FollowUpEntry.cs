using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Markup;

namespace Materials.Domain.ContentVersions;

public sealed record FollowUpEntry(ReferenceKind Kind, Guid ExternalId, string? Label, ReferenceRole Role, bool RequiredForCompletion)
{
    internal static string? KeyOf(FollowUpInput input)
        => TryParseKind(input.Kind, out var kind) && Markup.ExternalId.TryParse(input.Code, out var id) ? $"{kind}|{id}" : null;

    internal static Result<FollowUpEntry> Create(FollowUpInput input, string field, bool repeated, IReadOnlySet<Guid> requiredQuizIds)
    {
        var hasKind = TryParseKind(input.Kind, out var kind);
        var role = ReferenceDefaults.RoleFor(kind);
        var errors = new List<ValidationError>();
        if (!hasKind) errors.Add(ValidationError.ForField($"{field}.kind", CatalogErrorCodes.InvalidValue, "Rodzaj to quiz, exercise, test albo tool."));
        errors.AddRange(FieldRules.ExternalCode($"{field}.code", input.Code));
        errors.AddRange(FieldRules.MaxLength($"{field}.label", input.Label, ContentVersion.LabelMaxLength));
        if (input.Role is not null && !EnumText.TryParse(input.Role, out role)) errors.Add(ValidationError.ForField($"{field}.role", CatalogErrorCodes.InvalidValue, "Rola to checks albo suggests."));
        if (input.RequiredForCompletion && hasKind && kind != ReferenceKind.Quiz)
        {
            errors.Add(ValidationError.ForField($"{field}.requiredForCompletion", CatalogErrorCodes.NotAllowed, "Wymagane do ukończenia może być tylko odwołanie do quizu."));
        }

        if (repeated) errors.Add(ValidationError.ForField(field, CatalogErrorCodes.DuplicateValue, $"Pozycja {input.Kind} '{input.Code}' występuje więcej niż raz."));
        if (errors.Count > 0 || !Markup.ExternalId.TryParse(input.Code, out var externalId)) return Failure.Validation(errors);
        var required = input.RequiredForCompletion || (kind == ReferenceKind.Quiz && requiredQuizIds.Contains(externalId));
        return new FollowUpEntry(kind, externalId, input.Label, role, required);
    }

    private static bool TryParseKind(string? text, out ReferenceKind kind)
        => EnumText.TryParse(text, out kind) && ReferenceDefaults.FollowUpKinds.Contains(kind);
}
