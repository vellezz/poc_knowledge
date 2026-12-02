using Materials.Domain.BuildingBlocks;
using Materials.Domain.Experiences;
using MediatR;

namespace Materials.Application.Features.Experiences.UpsertExperience;

internal sealed class UpsertExperienceHandler(IExperienceRepository experiences) : IRequestHandler<UpsertExperienceCommand, Result<Upserted<ExperienceDto>>>
{
    public async Task<Result<Upserted<ExperienceDto>>> Handle(UpsertExperienceCommand command, CancellationToken cancellationToken)
    {
        var code = command.Code!.Value;
        var name = command.Input.Name!;
        var experience = await experiences.FindAsync(code, cancellationToken);
        if (experience is not null)
        {
            experience.Rename(name);
            return new Upserted<ExperienceDto>(ToDto(experience), Created: false);
        }

        experience = Experience.Create(code, name);
        experiences.Add(experience);
        return new Upserted<ExperienceDto>(ToDto(experience), Created: true);
    }

    private static ExperienceDto ToDto(Experience experience) => new(experience.Code.Value, experience.Name);
}
