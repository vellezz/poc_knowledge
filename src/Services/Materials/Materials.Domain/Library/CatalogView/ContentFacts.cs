using Materials.Domain.Codes;

namespace Materials.Domain.Library.CatalogView;

public sealed record ContentFacts(Guid ContentId, IReadOnlyList<ExperienceCode> Experiences)
{
    public bool Serves(ExperienceCode experience) => Experiences.Contains(experience);
}
