using Materials.Application.Editorial;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Domain.Markup;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

/// <summary>
/// Komenda zapisu po walidacji (<see cref="SaveVersionValidator"/>) jako dane szkicu dla domeny: pozycje „co dalej” z rolą
/// domyślną wg rodzaju, quizy wymagane do ukończenia z listy i z pozycji „co dalej” oznaczonych jako wymagane.
/// </summary>
internal static class ContentRevisionMapping
{
    public static ContentRevision ToRevision(this SaveVersionCommand command)
    {
        var followUps = (command.FollowUps ?? []).Select(ToEntry).ToList();
        var required = (command.RequiredQuizCodes ?? []).Select(ParseExternalId).ToHashSet();
        required.UnionWith(followUps.Where(f => f.RequiredForCompletion).Select(f => f.ExternalId));

        return new ContentRevision(
            command.Title.Trim(), command.Summary, command.DurationSec, command.Level, command.AgeBand,
            command.ReviewDueAt, command.IsMajorChange,
            CompletionRule.FromValidated(command.CompletionPercent, command.CompletionMinSec),
            command.MinAppVersion, command.AllowOffline, command.OfflineSizeBytes,
            DictionaryChecks.WellFormedExperiences(command.Experiences), [.. command.Tags ?? []],
            [.. (command.Persons ?? []).Select(p => new PersonCredit(p.PersonCode, EnumText.Parse<PersonRole>(p.Role)))],
            [.. (command.Sources ?? []).Select(s => new SourceEntry(s.Code, s.Text, s.Url, s.Doi))],
            [.. followUps.Select(f => f with { RequiredForCompletion = f.RequiredForCompletion || (f.Kind == ReferenceKind.Quiz && required.Contains(f.ExternalId)) })],
            required);
    }

    private static FollowUpEntry ToEntry(FollowUpItem item)
    {
        var kind = EnumText.Parse<ReferenceKind>(item.Kind);
        var role = item.Role is null ? ReferenceDefaults.RoleFor(kind) : EnumText.Parse<ReferenceRole>(item.Role);
        return new FollowUpEntry(kind, ParseExternalId(item.Code), item.Label, role, item.RequiredForCompletion);
    }

    private static Guid ParseExternalId(string code)
        => ExternalId.TryParse(code, out var id) ? id : throw new ArgumentException($"Kod '{code}' przeszedł walidację, a nie jest base62.", nameof(code));
}
