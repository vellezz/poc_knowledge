using Materials.Activity.Domain.Common;

namespace Materials.Activity.Domain.CatalogView;

/// <summary>Materiał jako całość (ulubione, ocena): experience wszystkich jego wersji, które są albo były opublikowane.</summary>
public sealed record ContentFacts(Guid ContentId, IReadOnlyList<string> Experiences)
{
    public bool Serves(string experience) => ExperienceAudience.Includes(Experiences, experience);
}
