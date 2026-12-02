using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.Infrastructure.Features.ContentVersions;

internal sealed record ContentVersionWithChildren(
    ContentVersionRow Version,
    List<ContentVersionExperienceRow> Experiences,
    List<ContentVersionTagRow> Tags,
    List<ContentVersionPersonRow> People,
    List<ContentVersionSourceRow> Sources,
    List<ContentVersionFollowUpRow> FollowUps,
    List<ContentVersionReferenceRow> References,
    List<ContentVersionMediaRow> Media);
