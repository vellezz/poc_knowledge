using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.ContentVersions;

public sealed record PersonCredit(DictionaryCode Code, PersonRole Role)
{
    internal static string? KeyOf(PersonCreditInput input)
        => !string.IsNullOrWhiteSpace(input.Code) && EnumText.TryParse<PersonRole>(input.Role, out var role) ? $"{input.Code.ToLowerInvariant()}|{role}" : null;

    internal static Result<PersonCredit> Create(PersonCreditInput input, string field, bool repeated)
    {
        var code = DictionaryCode.Create(input.Code, $"{field}.personCode");
        var errors = new List<ValidationError>();
        if (string.IsNullOrWhiteSpace(input.Code)) errors.Add(ValidationError.ForField($"{field}.personCode", CatalogErrorCodes.Required, "Kod osoby jest wymagany."));
        else if (!repeated && code.Failure is { } invalidCode) errors.AddRange(invalidCode.Errors);
        if (!EnumText.TryParse<PersonRole>(input.Role, out var role)) errors.Add(ValidationError.ForField($"{field}.role", CatalogErrorCodes.InvalidValue, "Rola osoby to author albo reviewer."));
        if (repeated) errors.Add(ValidationError.ForField(field, CatalogErrorCodes.DuplicateValue, $"Osoba '{input.Code}' w roli {input.Role} występuje więcej niż raz."));
        if (errors.Count > 0 || !code.TryGetValue(out var personCode, out _)) return Failure.Validation(errors);
        return new PersonCredit(personCode, role);
    }
}
