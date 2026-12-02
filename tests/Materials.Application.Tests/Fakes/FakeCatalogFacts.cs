using Materials.Application.Features.Library.Ports;
using Materials.Domain.Codes;
using Materials.Domain.Library.CatalogView;

namespace Materials.Application.Tests.Fakes;

/// <summary>Fakty Katalogu podane wprost; liczy wywołania portu dla wielu wersji naraz.</summary>
internal sealed class FakeCatalogFacts : ICatalogFacts
{
    public Dictionary<Guid, VersionFacts> Versions { get; } = [];

    public Dictionary<Guid, IReadOnlyList<ChecklistItemRef>> Checklists { get; } = [];

    public Dictionary<Guid, ContentFacts> Contents { get; } = [];

    public Dictionary<Guid, CourseFacts> Courses { get; } = [];

    public int VersionBatches { get; private set; }

    public VersionFacts Version(Guid contentId, string language = "pl", int? percent = 90, int? minSec = 60, Guid[]? quizzes = null, string experience = "mental")
    {
        var version = new VersionFacts(contentId, Guid.NewGuid(), LanguageCode.Create(language).Value, percent, minSec, quizzes ?? [], [ExperienceCode.Create(experience).Value]);
        Versions[version.VersionId] = version;
        Contents[contentId] = new ContentFacts(contentId, [ExperienceCode.Create(experience).Value]);
        return version;
    }

    public CourseFacts Course(params Guid[] lessonContents)
    {
        var course = new CourseFacts(Guid.NewGuid(), Guid.NewGuid(), Lang("pl"), [.. lessonContents.Select(c => new LessonFact(Guid.NewGuid(), c))], [Exp("mental")]);
        Courses[course.CourseVersionId] = course;
        return course;
    }

    public HashSet<string> Experiences { get; } = ["mental", "fizjo"];

    public Task<bool> ExperienceExistsAsync(ExperienceCode code, CancellationToken ct) => Task.FromResult(Experiences.Contains(code.Value));

    public Task<VersionFacts?> GetVersionAsync(Guid versionId, CancellationToken ct) => Task.FromResult(Versions.GetValueOrDefault(versionId));

    public Task<IReadOnlyDictionary<Guid, VersionFacts>> GetVersionsAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken ct)
    {
        VersionBatches++;
        return Task.FromResult<IReadOnlyDictionary<Guid, VersionFacts>>(Versions.Where(v => versionIds.Contains(v.Key)).ToDictionary());
    }

    public Task<IReadOnlyList<ChecklistItemRef>> GetChecklistItemsAsync(Guid versionId, CancellationToken ct)
        => Task.FromResult(Checklists.GetValueOrDefault(versionId) ?? []);

    public Task<ContentFacts?> GetContentAsync(Guid contentId, CancellationToken ct) => Task.FromResult(Contents.GetValueOrDefault(contentId));

    public Task<CourseFacts?> GetCourseVersionAsync(Guid courseVersionId, CancellationToken ct) => Task.FromResult(Courses.GetValueOrDefault(courseVersionId));

    public Task<IReadOnlyDictionary<Guid, CourseFacts>> GetCourseVersionsAsync(IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct)
        => Task.FromResult<IReadOnlyDictionary<Guid, CourseFacts>>(Courses.Where(c => courseVersionIds.Contains(c.Key)).ToDictionary());
}
