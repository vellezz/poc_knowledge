using Markdig.Syntax;
using Materials.Domain.Markup;
using Materials.Infrastructure.Markup.Parsing;
using static Materials.Infrastructure.Markup.MarkupErrorCodes;

namespace Materials.Infrastructure.Markup.Validation;

internal sealed class AttributeValidator(SyntaxErrors errors)
{
    private readonly HashSet<string> _ids = new(StringComparer.OrdinalIgnoreCase);

    public bool HasId(string id) => _ids.Contains(id);

    public void ValidateIdOnly(MarkupAttributes? attributes, MarkdownObject node, string what)
    {
        if (attributes is null)
        {
            return;
        }

        ReportProblems(attributes, node);
        RegisterId(attributes.Id, node);
        foreach (var (key, _) in attributes.Fields)
        {
            errors.Report(UnknownField, node, $"{what} przyjmuje tylko identyfikator {{#id}}, a nie pole „{key}”.");
        }
    }

    public void ValidateContainer(MarkupContainer container, BlockSpec spec)
    {
        ReportProblems(container.Attributes, container);
        RegisterId(container.Attributes.Id, container);
        ValidateFields(container, spec);
    }

    private void ValidateFields(MarkupContainer container, BlockSpec spec)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (key, value) in container.Attributes.Fields)
        {
            var field = spec.Fields.FirstOrDefault(f => f.Name == key);
            if (field is null)
            {
                var allowed = spec.Fields.Length == 0
                    ? "Ten blok nie ma pól."
                    : $"Dozwolone pola: {string.Join(", ", spec.Fields.Select(f => f.Name))}.";
                errors.Report(UnknownField, container, $"Blok :::{spec.Name} nie ma pola „{key}”. {allowed}");
                continue;
            }

            if (!seen.Add(key))
            {
                errors.Report(InvalidFieldValue, container, $"Pole „{key}” podano więcej niż raz.");
                continue;
            }

            switch (field.Kind)
            {
                case FieldKind.Text when string.IsNullOrWhiteSpace(value):
                    errors.Report(InvalidFieldValue, container, $"Pole „{key}” nie może być puste.");
                    break;
                case FieldKind.Code when !ValueFormats.IsCode(value):
                    errors.Report(InvalidCode, container, $"Niepoprawny kod „{value}” w polu „{key}”: {ValueFormats.CodeRule}.");
                    break;
                case FieldKind.ExternalId when !ExternalId.TryParse(value, out _):
                    errors.Report(InvalidCode, container, $"Niepoprawny identyfikator „{value}” w polu „{key}”: {ValueFormats.ExternalIdRule}.");
                    break;
                case FieldKind.ContentId when !ValueFormats.IsContentId(value):
                    errors.Report(InvalidCode, container, $"Niepoprawny identyfikator „{value}” w polu „{key}”: {ValueFormats.ContentIdRule}.");
                    break;
                case FieldKind.HttpsUrl when !ValueFormats.IsHttpsUrl(value):
                    errors.Report(InvalidFieldValue, container, $"Pole „{key}” musi być pełnym adresem https://…, a jest „{value}”.");
                    break;
                case FieldKind.Choice when !field.AllowedValues.Contains(value, StringComparer.Ordinal):
                    errors.Report(InvalidFieldValue, container,
                        $"Pole „{key}” przyjmuje wartości: {string.Join(", ", field.AllowedValues)}; podano „{value}”.");
                    break;
            }
        }

        foreach (var field in spec.Fields.Where(f => f.Required && !seen.Contains(f.Name)))
        {
            errors.Report(MissingField, container, $"Blok :::{spec.Name} wymaga pola „{field.Name}”.");
        }
    }

    private void RegisterId(string? id, MarkdownObject node)
    {
        if (id is null)
        {
            return;
        }

        if (!ValueFormats.IsCode(id))
        {
            errors.Report(InvalidId, node, $"Niepoprawny identyfikator „{id}”: {ValueFormats.CodeRule}.");
        }
        else if (!_ids.Add(id))
        {
            errors.Report(DuplicateId, node, $"Identyfikator „{id}” jest już użyty wcześniej w treści.");
        }
    }

    private void ReportProblems(MarkupAttributes attributes, MarkdownObject node)
    {
        foreach (var (code, message) in attributes.Problems)
        {
            errors.Report(code, node, message);
        }
    }
}
