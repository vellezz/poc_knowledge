using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Experiences;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

/// <summary>Usunięcie twarde, zablokowane, gdy kodu używa jakakolwiek wersja.</summary>
internal sealed class DeleteExperienceHandler(IExperienceRepository experiences, ICatalogUnitOfWork unitOfWork)
    : IRequestHandler<DeleteExperience, Result<Done>>
{
    public async Task<Result<Done>> Handle(DeleteExperience request, CancellationToken ct)
    {
        var experience = await experiences.FindAsync(request.Code, ct);
        if (experience is null)
        {
            return DictionaryFailures.ExperienceNotFound(request.Code);
        }

        var deletion = experience.Delete(await experiences.IsUsedByVersionsAsync(experience, ct));
        if (!deletion.IsSuccess)
        {
            return deletion;
        }

        experiences.Remove(experience);
        await unitOfWork.SaveChangesAsync(ct);
        return Done.Value;
    }
}
