using Materials.Domain.Codes;

namespace Materials.Domain.Library.CatalogView;

/// <summary>Materiał jako całość (ulubione, ocena): experience wszystkich jego wersji, które są albo były opublikowane.</summary>
public sealed record ContentFacts(Guid ContentId, IReadOnlyList<ExperienceCode> Experiences)
{
    public bool Serves(ExperienceCode experience) => Experiences.Contains(experience);
}
