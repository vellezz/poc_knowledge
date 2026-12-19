using Materials.Application.Editorial;
using Materials.Application.Features.ContentVersions.GetVersion;
using Materials.Application.Features.ContentVersions.SaveVersion;
using Materials.Application.Features.CourseVersions.GetCourseVersion;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;
using Materials.Domain.Markup;

namespace Materials.Infrastructure.Features.Common;

internal static class VersionDetails
{
    public static VersionDetail From(ContentVersion v, MarkupResult body, bool isStale)
        => new(
            v.Id.Value, v.ContentId.Value, v.Language.Value, v.VersionNo.Value, EnumText.ToText(v.State),
            v.Title, v.Summary, v.DurationSec, v.Level, v.AgeBand,
            v.ReviewComment, v.PublishedAt, v.ReviewDueAt, v.IsMajorChange,
            v.SourceVersionId?.Value, isStale,
            v.Completion.Percent, v.Completion.MinSec,
            v.Body.Markdown, body.BodyJson, body.BodyText, v.Body.FormatVersion, MarkupFormat.SchemaVersion,
            v.MinAppVersion, v.AllowOffline, v.OfflineSizeBytes,
            RowVersionText.Format(v.RowVersion),
            [.. v.Experiences.Select(e => e.Code.Value).Order(StringComparer.Ordinal)],
            [.. v.Tags.Select(t => t.Code.Value).Order(StringComparer.Ordinal)],
            [.. v.People.OrderBy(p => p.Order).Select(p => new VersionPersonDto(p.Code.Value, EnumText.ToText(p.Role), p.Order))],
            [.. v.Sources.OrderBy(s => s.Order).Select(s => new SourceItem(s.Code, s.Text, s.Url, s.Doi))],
            [.. v.FollowUps.OrderBy(f => f.Order).Select(f => new FollowUpDto(
                EnumText.ToText(f.Kind), ExternalId.Format(f.ExternalId), f.Label, EnumText.ToText(f.Role), f.RequiredForCompletion, f.Order))],
            [.. v.References
                .OrderBy(r => r.Placement).ThenBy(r => r.Kind).ThenBy(r => r.Code).ThenBy(r => r.ExternalId)
                .Select(Reference)],
            [.. v.Media.Select(m => ExternalId.Format(m.MediaId)).Order(StringComparer.Ordinal)],
            [.. v.References.Where(r => r is { Kind: ReferenceKind.Quiz, RequiredForCompletion: true, ExternalId: not null })
                .Select(r => ExternalId.Format(r.ExternalId!.Value)).Distinct().Order(StringComparer.Ordinal)]);

    public static CourseVersionDetail From(CourseVersion v, MarkupResult body, bool isStale, IReadOnlyDictionary<ContentId, LessonContent> lessons)
        => new(
            v.Id.Value, v.CourseId.Value, v.Language.Value, v.VersionNo.Value, EnumText.ToText(v.State),
            v.Title, v.Summary, v.DurationSec, v.Level, v.AgeBand,
            v.ReviewComment, v.PublishedAt, v.ReviewDueAt, v.IsMajorChange,
            v.SourceVersionId?.Value, isStale,
            v.Body.Markdown, body.BodyJson, body.BodyText, v.Body.FormatVersion, MarkupFormat.SchemaVersion,
            RowVersionText.Format(v.RowVersion),
            [.. v.Experiences.Select(e => e.Code.Value).Order(StringComparer.Ordinal)],
            [.. v.Tags.Select(t => t.Code.Value).Order(StringComparer.Ordinal)],
            [.. v.Modules.OrderBy(m => m.Order).Select(m => new CourseModuleDto(
                m.Id.Value, m.Title, m.Order,
                [.. m.Lessons.OrderBy(l => l.Order).Select(l => new LessonDto(
                    l.Id.Value, l.ContentId.Value, l.Order, lessons[l.ContentId].Type, lessons[l.ContentId].Versions))]))],
            [.. v.Media.Select(m => ExternalId.Format(m.MediaId)).Order(StringComparer.Ordinal)]);

    public sealed record LessonContent(string Type, IReadOnlyList<LessonVersionDto> Versions);

    private static ReferenceDto Reference(VersionReference r) => new(
        EnumText.ToText(r.Kind),
        CodeOf(r),
        EnumText.ToText(r.Placement),
        r.Role is { } role ? EnumText.ToText(role) : null,
        r.RequiredForCompletion);

    // A content is addressed by its id as a GUID, like on the API edge; quizzes and other external objects by base62.
    private static string CodeOf(VersionReference r) => r switch
    {
        { Kind: ReferenceKind.Content, ExternalId: { } contentId } => contentId.ToString(),
        { ExternalId: { } id } => ExternalId.Format(id),
        _ => r.Code ?? string.Empty,
    };
}
