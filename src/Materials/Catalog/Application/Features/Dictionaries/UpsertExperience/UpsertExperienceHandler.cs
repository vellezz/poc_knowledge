using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Experiences;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

/// <summary>Słownik experience (D8): nowy wpis bez migracji.</summary>
internal sealed class UpsertExperienceHandler(IExperienceRepository experiences, ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence)
    : IRequestHandler<UpsertExperience, Result<Upserted<ExperienceDto>>>
{
    public async Task<Result<Upserted<ExperienceDto>>> Handle(UpsertExperience request, CancellationToken ct)
    {
        var errors = new List<ValidationError>();
        var code = DictionaryCode.Create(request.Code);
        if (!code.IsSuccess)
        {
            errors.AddRange(code.Failure!.Errors);
        }

        FieldRules.RequiredText(errors, "name", request.Input.Name, Experience.NameMaxLength);
        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

        var name = request.Input.Name!;
        return await DictionaryUpsert.WithRetryAsync<Upserted<ExperienceDto>>(unitOfWork, persistence, async () =>
        {
            var experience = await experiences.FindAsync(code.Value.Value, ct);
            var created = experience is null;
            if (experience is null)
            {
                experience = Experience.Create(code.Value, name);
                experiences.Add(experience);
            }
            else
            {
                experience.Rename(name);
            }

            return () => new Upserted<ExperienceDto>(new ExperienceDto(experience.Code.Value, experience.Name), created);
        }, ct);
    }
}
