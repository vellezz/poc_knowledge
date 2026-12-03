using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Experiences;
using MediatR;

namespace Materials.Application.Features.Experiences.UpsertExperience;

internal sealed class UpsertExperienceHandler(IExperienceRepository experiences) : IRequestHandler<UpsertExperienceCommand, Result<Upserted<ExperienceDto>>>
{
    public async Task<Result<Upserted<ExperienceDto>>> Handle(UpsertExperienceCommand command, CancellationToken cancellationToken)
    {
        if (!ExperienceCode.Create(command.Code).TryGetValue(out var code, out var invalidCode)) return invalidCode;
        var experience = await experiences.FindAsync(code, cancellationToken);
        if (experience is not null)
        {
            if (experience.Rename(command.Input.Name).TryGetFailure(out var invalid)) return invalid;
            return new Upserted<ExperienceDto>(ToDto(experience), Created: false);
        }

        if (!Experience.Create(code, command.Input.Name).TryGetValue(out experience, out var failure)) return failure;
        experiences.Add(experience);
        return new Upserted<ExperienceDto>(ToDto(experience), Created: true);
    }

    private static ExperienceDto ToDto(Experience experience) => new(experience.Code.Value, experience.Name);
}
