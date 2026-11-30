using Materials.Catalog.Common;
using Materials.Catalog.Conversion;
using Materials.Catalog.Entities;
using Materials.Shared.Results;

namespace Materials.Catalog.Versions;

/// <summary>
/// Walidacja pól komendy zapisu bez bazy: wymagane pola, zakresy, długości, rodzaje i role, powtórzenia,
/// składnia kodów zewnętrznych. Zwraca dane gotowe do zapisu (pozycje z błędami są pomijane) i dopisuje błędy.
/// </summary>
internal static class VersionCommandValidator
{
    internal const int TitleMaxLength = 300;
    internal const int ShortCodeMaxLength = 32; // Level, AgeBand (D12)
    private const int MinAppVersionMaxLength = 20;
    private const int LabelMaxLength = 300;
    private const int UrlMaxLength = 2000;
    private const int DoiMaxLength = 200;
    public const int MaxItems = 100;

    private static readonly ReferenceKind[] FollowUpKinds = [ReferenceKind.Quiz, ReferenceKind.Exercise, ReferenceKind.Test, ReferenceKind.Tool];

    public static VersionData Validate(SaveVersionCommand cmd, List<ValidationError> errors)
    {
        FieldRules.RequiredText(errors, "title", cmd.Title, TitleMaxLength);
        FieldRules.MaxLength(errors, "level", cmd.Level, ShortCodeMaxLength);
        FieldRules.MaxLength(errors, "ageBand", cmd.AgeBand, ShortCodeMaxLength);
        FieldRules.MaxLength(errors, "minAppVersion", cmd.MinAppVersion, MinAppVersionMaxLength);
        FieldRules.Range(errors, "durationSec", cmd.DurationSec, 0);
        FieldRules.Range(errors, "completionPercent", cmd.CompletionPercent, 1, 100);
        FieldRules.Range(errors, "completionMinSec", cmd.CompletionMinSec, 0);
        FieldRules.Range(errors, "offlineSizeBytes", cmd.OfflineSizeBytes, 0);

        var experiences = DistinctCodes(errors, "experiences", Capped(errors, "experiences", cmd.Experiences));
        var tags = DistinctCodes(errors, "tags", Capped(errors, "tags", cmd.Tags));
        var persons = Persons(errors, Capped(errors, "persons", cmd.Persons));
        var sources = Sources(errors, Capped(errors, "sources", cmd.Sources));
        var followUps = FollowUps(errors, Capped(errors, "followUps", cmd.FollowUps));
        var required = RequiredQuizIds(errors, Capped(errors, "requiredQuizCodes", cmd.RequiredQuizCodes));
        required.UnionWith(followUps.Where(f => f.RequiredForCompletion).Select(f => f.ExternalId));

        return new VersionData(
            cmd.Title?.Trim() ?? string.Empty, cmd.Summary, cmd.DurationSec, cmd.Level, cmd.AgeBand,
            cmd.ReviewDueAt, cmd.IsMajorChange,
            cmd.CompletionPercent, cmd.CompletionMinSec,
            cmd.MinAppVersion, cmd.AllowOffline, cmd.OfflineSizeBytes,
            experiences, tags, persons, sources,
            [.. followUps.Select(f => f with { RequiredForCompletion = f.RequiredForCompletion || (f.Kind == ReferenceKind.Quiz && required.Contains(f.ExternalId)) })],
            required);
    }

    /// <summary>Lista komendy z limitem liczby pozycji; za długa jest zgłaszana i dalej traktowana jak pusta.</summary>
    internal static IReadOnlyList<T> Capped<T>(List<ValidationError> errors, string field, IReadOnlyList<T>? items)
    {
        if (items is null)
        {
            return [];
        }

        if (items.Count > MaxItems)
        {
            errors.Add(ValidationError.ForField(field, CatalogErrors.TooLarge, $"Lista może mieć najwyżej {MaxItems} pozycji."));
            return [];
        }

        return items;
    }

    /// <summary>Kody bez powtórzeń (bez rozróżniania wielkości liter, jak indeksy unikalne w bazie).</summary>
    internal static List<string> DistinctCodes(List<ValidationError> errors, string field, IReadOnlyList<string> codes)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        for (var i = 0; i < codes.Count; i++)
        {
            var code = codes[i];
            if (string.IsNullOrWhiteSpace(code))
            {
                errors.Add(ValidationError.ForField($"{field}[{i}]", CatalogErrors.Required, "Kod nie może być pusty."));
            }
            else if (!seen.Add(code))
            {
                errors.Add(ValidationError.ForField($"{field}[{i}]", CatalogErrors.DuplicateValue, $"Kod '{code}' występuje więcej niż raz."));
            }
            else
            {
                result.Add(code);
            }
        }

        return result;
    }

    private static List<(string Code, PersonRole Role)> Persons(List<ValidationError> errors, IReadOnlyList<PersonRef> persons)
    {
        var seen = new HashSet<(string, PersonRole)>(new CodeRoleComparer());
        var result = new List<(string, PersonRole)>();
        for (var i = 0; i < persons.Count; i++)
        {
            var person = persons[i];
            var valid = true;
            if (string.IsNullOrWhiteSpace(person?.PersonCode))
            {
                errors.Add(ValidationError.ForField($"persons[{i}].personCode", CatalogErrors.Required, "Kod osoby jest wymagany."));
                valid = false;
            }

            if (!EnumText.TryParse<PersonRole>(person?.Role, out var role))
            {
                errors.Add(ValidationError.ForField($"persons[{i}].role", CatalogErrors.InvalidValue, "Rola osoby to author albo reviewer."));
                valid = false;
            }

            if (!valid)
            {
                continue;
            }

            if (!seen.Add((person!.PersonCode, role)))
            {
                errors.Add(ValidationError.ForField($"persons[{i}]", CatalogErrors.DuplicateValue, $"Osoba '{person.PersonCode}' w roli {person.Role} występuje więcej niż raz."));
                continue;
            }

            result.Add((person.PersonCode, role));
        }

        return result;
    }

    private static List<SourceItem> Sources(List<ValidationError> errors, IReadOnlyList<SourceItem> sources)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<SourceItem>();
        for (var i = 0; i < sources.Count; i++)
        {
            var source = sources[i];
            var before = errors.Count;
            FieldRules.RequiredText(errors, $"sources[{i}].code", source?.Code, FieldRules.CodeMaxLength);
            FieldRules.RequiredText(errors, $"sources[{i}].text", source?.Text);
            FieldRules.MaxLength(errors, $"sources[{i}].url", source?.Url, UrlMaxLength);
            FieldRules.MaxLength(errors, $"sources[{i}].doi", source?.Doi, DoiMaxLength);
            if (errors.Count > before)
            {
                continue;
            }

            if (!seen.Add(source!.Code))
            {
                errors.Add(ValidationError.ForField($"sources[{i}].code", CatalogErrors.DuplicateValue, $"Źródło '{source.Code}' występuje więcej niż raz."));
                continue;
            }

            result.Add(source);
        }

        return result;
    }

    private static List<FollowUpData> FollowUps(List<ValidationError> errors, IReadOnlyList<FollowUpItem> items)
    {
        var result = new List<FollowUpData>();
        var seen = new HashSet<(ReferenceKind, Guid)>();
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var before = errors.Count;
            var field = $"followUps[{i}]";

            var kindOk = EnumText.TryParse<ReferenceKind>(item?.Kind, out var kind) && FollowUpKinds.Contains(kind);
            if (!kindOk)
            {
                errors.Add(ValidationError.ForField($"{field}.kind", CatalogErrors.InvalidValue, "Rodzaj to quiz, exercise, test albo tool."));
            }

            FieldRules.ExternalCode(errors, $"{field}.code", item?.Code, out var externalId);
            FieldRules.MaxLength(errors, $"{field}.label", item?.Label, LabelMaxLength);

            ReferenceRole? role = null;
            if (item?.Role is not null)
            {
                if (EnumText.TryParse<ReferenceRole>(item.Role, out var parsed))
                {
                    role = parsed;
                }
                else
                {
                    errors.Add(ValidationError.ForField($"{field}.role", CatalogErrors.InvalidValue, "Rola to checks albo suggests."));
                }
            }

            if (item?.RequiredForCompletion == true && kindOk && kind != ReferenceKind.Quiz)
            {
                errors.Add(ValidationError.ForField($"{field}.requiredForCompletion", CatalogErrors.NotAllowed,
                    "Wymagane do ukończenia może być tylko odwołanie do quizu."));
            }

            if (errors.Count == before && !seen.Add((kind, externalId)))
            {
                errors.Add(ValidationError.ForField(field, CatalogErrors.DuplicateValue, $"Pozycja {item!.Kind} '{item.Code}' występuje więcej niż raz."));
            }

            if (errors.Count == before)
            {
                result.Add(new FollowUpData(kind, externalId, item!.Label, role ?? ReferenceDefaults.RoleFor(kind), item.RequiredForCompletion));
            }
        }

        return result;
    }

    private static HashSet<Guid> RequiredQuizIds(List<ValidationError> errors, IReadOnlyList<string> codes)
    {
        var result = new HashSet<Guid>();
        for (var i = 0; i < codes.Count; i++)
        {
            if (FieldRules.ExternalCode(errors, $"requiredQuizCodes[{i}]", codes[i], out var id))
            {
                result.Add(id);
            }
        }

        return result;
    }

    private sealed class CodeRoleComparer : IEqualityComparer<(string Code, PersonRole Role)>
    {
        public bool Equals((string Code, PersonRole Role) x, (string Code, PersonRole Role) y)
            => x.Role == y.Role && StringComparer.OrdinalIgnoreCase.Equals(x.Code, y.Code);

        public int GetHashCode((string Code, PersonRole Role) obj)
            => HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Code), obj.Role);
    }
}
