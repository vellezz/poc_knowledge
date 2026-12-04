using Materials.Domain.Codes;
using Materials.Domain.Library.CatalogView;

namespace Materials.Application.Features.Library.Ports;

public interface ICatalogFacts
{
    Task<VersionFacts?> GetVersionAsync(Guid versionId, CancellationToken ct);

    Task<IReadOnlyDictionary<Guid, VersionFacts>> GetVersionsAsync(IReadOnlyCollection<Guid> versionIds, CancellationToken ct);

    Task<IReadOnlyList<ChecklistItemRef>> GetChecklistItemsAsync(Guid versionId, CancellationToken ct);

    Task<ContentFacts?> GetContentAsync(Guid contentId, CancellationToken ct);

    Task<PublishedCourseFacts?> GetCourseAsync(Guid courseId, CancellationToken ct);

    Task<CourseFacts?> GetCourseVersionAsync(Guid courseVersionId, CancellationToken ct);

    Task<IReadOnlyDictionary<Guid, CourseFacts>> GetCourseVersionsAsync(IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct);

    Task<bool> ExperienceExistsAsync(ExperienceCode code, CancellationToken ct);
}
