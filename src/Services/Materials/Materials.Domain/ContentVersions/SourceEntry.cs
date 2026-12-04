using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;

namespace Materials.Domain.ContentVersions;

public sealed record SourceEntry(string Code, string Text, string? Url, string? Doi)
{
    // Only a source that is otherwise correct counts as a repetition, so a broken entry is reported once, for what is wrong with it.
    internal static string? KeyOf(SourceInput input) => Create(input, string.Empty, repeated: false).IsSuccess ? input.Code?.ToLowerInvariant() : null;

    internal static Result<SourceEntry> Create(SourceInput input, string field, bool repeated)
    {
        List<ValidationError> errors =
        [
            .. FieldRules.Required($"{field}.code", input.Code, ContentVersion.SourceCodeMaxLength),
            .. FieldRules.Required($"{field}.text", input.Text),
            .. FieldRules.MaxLength($"{field}.url", input.Url, ContentVersion.UrlMaxLength),
            .. FieldRules.MaxLength($"{field}.doi", input.Doi, ContentVersion.DoiMaxLength),
        ];
        if (repeated) errors.Add(ValidationError.ForField($"{field}.code", CatalogErrorCodes.DuplicateValue, $"Źródło '{input.Code}' występuje więcej niż raz."));
        if (errors.Count > 0 || input.Code is null || input.Text is null) return Failure.Validation(errors);
        return new SourceEntry(input.Code, input.Text, input.Url, input.Doi);
    }
}
