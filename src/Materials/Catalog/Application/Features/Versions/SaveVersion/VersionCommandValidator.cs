using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Shared.Domain;
using ReferenceKind = Materials.Catalog.Domain.Common.ReferenceKind;
using ReferenceRole = Materials.Catalog.Domain.Common.ReferenceRole;
using PersonRole = Materials.Catalog.Domain.Common.PersonRole;
using EnumText = Materials.Catalog.Domain.Common.EnumText;

namespace Materials.Catalog.Application.Features.Versions;

/// <summary>
/// Walidacja pól komendy zapisu bez bazy: wymagane pola, zakresy, długości, rodzaje i role, powtórzenia,
/// składnia kodów zewnętrznych. Zwraca dane szkicu gotowe do zapisu (pozycje z błędami są pomijane) i dopisuje błędy.
/// Limity i reguły pochodzą z domeny.
/// </summary>
internal static class VersionCommandValidator
{
    public static ContentRevision Validate(SaveVersionCommand cmd, List<ValidationError> errors)
    {
        FieldRules.RequiredText(errors, "title", cmd.Title, ContentVersion.TitleMaxLength);
        FieldRules.MaxLength(errors, "level", cmd.Level, ContentVersion.ShortCodeMaxLength);
        FieldRules.MaxLength(errors, "ageBand", cmd.AgeBand, ContentVersion.ShortCodeMaxLength);
        FieldRules.MaxLength(errors, "minAppVersion", cmd.MinAppVersion, ContentVersion.MinAppVersionMaxLength);
        FieldRules.Range(errors, "durationSec", cmd.DurationSec, 0);
        var completion = CompletionRule.Create(cmd.CompletionPercent, cmd.CompletionMinSec);
        if (!completion.IsSuccess)
        {
            errors.AddRange(completion.Failure!.Errors);
        }

        FieldRules.Range(errors, "offlineSizeBytes", cmd.OfflineSizeBytes, 0);

        var experiences = DistinctCodes(errors, "experiences", Capped(errors, "experiences", cmd.Experiences));
        var tags = DistinctCodes(errors, "tags", Capped(errors, "tags", cmd.Tags));
        var persons = Persons(errors, Capped(errors, "persons", cmd.Persons));
        var sources = Sources(errors, Capped(errors, "sources", cmd.Sources));
        var followUps = FollowUps(errors, Capped(errors, "followUps", cmd.FollowUps));
        var required = RequiredQuizIds(errors, Capped(errors, "requiredQuizCodes", cmd.RequiredQuizCodes));
        required.UnionWith(followUps.Where(f => f.RequiredForCompletion).Select(f => f.ExternalId));

        return new ContentRevision(
            cmd.Title?.Trim() ?? string.Empty, cmd.Summary, cmd.DurationSec, cmd.Level, cmd.AgeBand,
            cmd.ReviewDueAt, cmd.IsMajorChange,
            completion.IsSuccess ? completion.Value : CompletionRule.None,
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

        if (items.Count > ContentVersion.MaxItems)
        {
            errors.Add(ValidationError.ForField(field, CatalogErrors.TooLarge, $"Lista może mieć najwyżej {ContentVersion.MaxItems} pozycji."));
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

    private static List<PersonCredit> Persons(List<ValidationError> errors, IReadOnlyList<PersonRef> persons)
    {
        var seen = new HashSet<(string, PersonRole)>(new CodeRoleComparer());
        var result = new List<PersonCredit>();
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

            result.Add(new PersonCredit(person.PersonCode, role));
        }

        return result;
    }

    private static List<SourceEntry> Sources(List<ValidationError> errors, IReadOnlyList<SourceItem> sources)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<SourceEntry>();
        for (var i = 0; i < sources.Count; i++)
        {
            var source = sources[i];
            var before = errors.Count;
            FieldRules.RequiredText(errors, $"sources[{i}].code", source?.Code, ContentVersion.SourceCodeMaxLength);
            FieldRules.RequiredText(errors, $"sources[{i}].text", source?.Text);
            FieldRules.MaxLength(errors, $"sources[{i}].url", source?.Url, ContentVersion.UrlMaxLength);
            FieldRules.MaxLength(errors, $"sources[{i}].doi", source?.Doi, ContentVersion.DoiMaxLength);
            if (errors.Count > before)
            {
                continue;
            }

            if (!seen.Add(source!.Code))
            {
                errors.Add(ValidationError.ForField($"sources[{i}].code", CatalogErrors.DuplicateValue, $"Źródło '{source.Code}' występuje więcej niż raz."));
                continue;
            }

            result.Add(new SourceEntry(source.Code, source.Text, source.Url, source.Doi));
        }

        return result;
    }

    private static List<FollowUpEntry> FollowUps(List<ValidationError> errors, IReadOnlyList<FollowUpItem> items)
    {
        var result = new List<FollowUpEntry>();
        var seen = new HashSet<(ReferenceKind, Guid)>();
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var before = errors.Count;
            var field = $"followUps[{i}]";

            var kindOk = EnumText.TryParse<ReferenceKind>(item?.Kind, out var kind) && ReferenceDefaults.FollowUpKinds.Contains(kind);
            if (!kindOk)
            {
                errors.Add(ValidationError.ForField($"{field}.kind", CatalogErrors.InvalidValue, "Rodzaj to quiz, exercise, test albo tool."));
            }

            FieldRules.ExternalCode(errors, $"{field}.code", item?.Code, out var externalId);
            FieldRules.MaxLength(errors, $"{field}.label", item?.Label, ContentVersion.LabelMaxLength);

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
                result.Add(new FollowUpEntry(kind, externalId, item!.Label, role ?? ReferenceDefaults.RoleFor(kind), item.RequiredForCompletion));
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
