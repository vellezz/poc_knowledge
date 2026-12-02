using Materials.Application.Features.ContentVersions.GetVersion;
using Materials.Application.Features.ContentVersions.SaveVersion;
using Materials.Application.Features.CourseVersions.GetCourseVersion;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Markup;
using Materials.Infrastructure.Features.ContentVersions;
using Materials.Infrastructure.Features.CourseVersions;
using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.Infrastructure.Features.Common;

/// <summary>Szczegóły wersji dla panelu z wierszy modelu odczytu: enumy jako tekst, identyfikatory zewnętrzne jako base62 (D19).</summary>
internal static class VersionDetails
{
    public static VersionDetail From(ContentVersionWithChildren loaded, bool isStale)
    {
        var v = loaded.Version;
        return new VersionDetail(
            v.Id, v.ContentId, v.Language.Value, v.VersionNo, EnumText.ToText(v.State),
            v.Title, v.Summary, v.DurationSec, v.Level, v.AgeBand,
            v.ReviewComment, v.PublishedAt, v.ReviewDueAt, v.IsMajorChange,
            v.SourceVersionId, isStale,
            v.CompletionPercent, v.CompletionMinSec,
            v.BodyMarkdown, v.BodyJson, v.BodyText, v.BodyFormatVersion, v.BodySchemaVersion,
            v.MinAppVersion, v.AllowOffline, v.OfflineSizeBytes,
            Convert.ToBase64String(v.RowVersion),
            [.. loaded.Experiences.Select(e => e.ExperienceCode.Value).Order(StringComparer.Ordinal)],
            [.. loaded.Tags.Select(t => t.TagCode).Order(StringComparer.Ordinal)],
            [.. loaded.People.OrderBy(p => p.Order).Select(p => new VersionPersonDto(p.PersonCode, EnumText.ToText(p.Role), p.Order))],
            [.. loaded.Sources.OrderBy(s => s.Order).Select(s => new SourceItem(s.Code, s.Text, s.Url, s.Doi))],
            [.. loaded.FollowUps.OrderBy(f => f.Order).Select(f => new FollowUpDto(
                EnumText.ToText(f.Kind), ExternalId.Format(f.ExternalId), f.Label, EnumText.ToText(f.Role), f.RequiredForCompletion, f.Order))],
            [.. loaded.References
                .OrderBy(r => r.Placement).ThenBy(r => r.Kind).ThenBy(r => r.Code).ThenBy(r => r.ExternalId)
                .Select(Reference)],
            [.. loaded.Media.Select(m => ExternalId.Format(m.MediaId)).Order(StringComparer.Ordinal)],
            [.. loaded.References.Where(r => r is { Kind: ReferenceKind.Quiz, RequiredForCompletion: true, ExternalId: not null })
                .Select(r => ExternalId.Format(r.ExternalId!.Value)).Distinct().Order(StringComparer.Ordinal)]);
    }

    public static ReferenceDto Reference(ContentVersionReferenceRow r) => new(
        EnumText.ToText(r.Kind),
        r.ExternalId is { } id ? ExternalId.Format(id) : r.Code ?? string.Empty,
        EnumText.ToText(r.Placement),
        r.Role is { } role ? EnumText.ToText(role) : null,
        r.RequiredForCompletion);

    public static CourseVersionDetail From(CourseVersionWithChildren loaded, bool isStale)
    {
        var v = loaded.Version;
        return new CourseVersionDetail(
            v.Id, v.CourseId, v.Language.Value, v.VersionNo, EnumText.ToText(v.State),
            v.Title, v.Summary, v.DurationSec, v.Level, v.AgeBand,
            v.ReviewComment, v.PublishedAt, v.ReviewDueAt, v.IsMajorChange,
            v.SourceVersionId, isStale, Convert.ToBase64String(v.RowVersion),
            [.. loaded.Experiences.Select(e => e.ExperienceCode.Value).Order(StringComparer.Ordinal)],
            [.. loaded.Tags.Select(t => t.TagCode).Order(StringComparer.Ordinal)],
            [.. loaded.Modules.OrderBy(m => m.Module.Order).Select(m => new CourseModuleDto(
                m.Module.Id, m.Module.Title, m.Module.Order,
                [.. m.Lessons.OrderBy(l => l.Order).Select(l => new LessonDto(l.Id, l.ContentId, l.Order))]))]);
    }
}
