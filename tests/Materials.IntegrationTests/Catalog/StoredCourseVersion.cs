using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.IntegrationTests.Catalog;

/// <summary>Wersja kursu odczytana wprost z bazy: kolumny wiersza wersji, jej experience, tagi i moduły z lekcjami.</summary>
internal sealed class StoredCourseVersion(
    CourseVersionRow version,
    List<CourseVersionExperienceRow> experiences,
    List<CourseVersionTagRow> tags,
    List<StoredCourseModule> modules)
{
    public Guid Id => version.Id;
    public Guid CourseId => version.CourseId;
    public string Language => version.Language.Value;
    public int VersionNo => version.VersionNo;
    public VersionState State => version.State;
    public string Title => version.Title;
    public string? Summary => version.Summary;
    public int? DurationSec => version.DurationSec;
    public string? Level => version.Level;
    public string? AgeBand => version.AgeBand;
    public string? ReviewComment => version.ReviewComment;
    public DateTimeOffset? PublishedAt => version.PublishedAt;
    public DateOnly? ReviewDueAt => version.ReviewDueAt;
    public bool IsMajorChange => version.IsMajorChange;
    public Guid? SourceVersionId => version.SourceVersionId;
    public byte[] RowVersion => version.RowVersion;

    public List<CourseVersionExperienceRow> Experiences => experiences;
    public List<CourseVersionTagRow> Tags => tags;
    public List<StoredCourseModule> Modules => modules;
}
