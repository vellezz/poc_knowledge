using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.Infrastructure.Features.ContentVersions;

/// <summary>Wiersz wersji materiału z wierszami jej kolekcji (złączonymi po <c>VersionId</c>).</summary>
internal sealed record ContentVersionWithChildren(
    ContentVersionRow Version,
    List<ContentVersionExperienceRow> Experiences,
    List<ContentVersionTagRow> Tags,
    List<ContentVersionPersonRow> People,
    List<ContentVersionSourceRow> Sources,
    List<ContentVersionFollowUpRow> FollowUps,
    List<ContentVersionReferenceRow> References,
    List<ContentVersionMediaRow> Media);
