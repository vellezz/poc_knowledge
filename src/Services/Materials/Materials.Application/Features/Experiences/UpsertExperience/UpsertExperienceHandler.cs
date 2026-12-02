using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Experiences;

namespace Materials.Application.Features.Experiences.UpsertExperience;

internal sealed class UpsertExperienceHandler(IExperienceRepository experiences) : ICommandHandler<UpsertExperience, Result<Upserted<ExperienceDto>>>
{
    public async Task<Result<Upserted<ExperienceDto>>> Handle(UpsertExperience command, CancellationToken cancellationToken)
    {
        var name = command.Input.Name!;
        var experience = await experiences.FindAsync(command.Code, cancellationToken);
        if (experience is not null)
        {
            experience.Rename(name);
            return new Upserted<ExperienceDto>(ToDto(experience), Created: false);
        }

        experience = Experience.Create(DictionaryCode.FromTrusted(command.Code), name);
        experiences.Add(experience);
        return new Upserted<ExperienceDto>(ToDto(experience), Created: true);
    }

    private static ExperienceDto ToDto(Experience experience) => new(experience.Code.Value, experience.Name);
}
