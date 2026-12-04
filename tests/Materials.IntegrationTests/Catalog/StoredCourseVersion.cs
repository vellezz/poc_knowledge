using Materials.Application.Editorial;
using Materials.Domain.Common;
using Materials.Domain.CourseVersions;

namespace Materials.IntegrationTests.Catalog;

internal sealed class StoredCourseVersion(CourseVersion version)
{
    public Guid Id => version.Id.Value;
    public Guid CourseId => version.CourseId.Value;
    public string Language => version.Language.Value;
    public int VersionNo => version.VersionNo.Value;
    public VersionState State => version.State;
    public string Title => version.Title;
    public string? Summary => version.Summary;
    public string BodyMarkdown => version.Body.Markdown;
    public int? DurationSec => version.DurationSec;
    public string? Level => version.Level;
    public string? AgeBand => version.AgeBand;
    public string? ReviewComment => version.ReviewComment;
    public DateTimeOffset? PublishedAt => version.PublishedAt;
    public DateOnly? ReviewDueAt => version.ReviewDueAt;
    public bool IsMajorChange => version.IsMajorChange;
    public Guid? SourceVersionId => version.SourceVersionId?.Value;
    public string RowVersion => RowVersionText.Format(version.RowVersion);

    public IReadOnlyCollection<CourseExperience> Experiences => version.Experiences;
    public IReadOnlyCollection<CourseTag> Tags => version.Tags;
    public List<StoredCourseModule> Modules => [.. version.Modules.Select(m => new StoredCourseModule(m))];
}
