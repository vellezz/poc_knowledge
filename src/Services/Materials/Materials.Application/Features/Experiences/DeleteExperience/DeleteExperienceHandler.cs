using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Experiences;
using MediatR;

namespace Materials.Application.Features.Experiences.DeleteExperience;

internal sealed class DeleteExperienceHandler(IExperienceRepository experiences) : IRequestHandler<DeleteExperienceCommand, Result>
{
    public async Task<Result> Handle(DeleteExperienceCommand command, CancellationToken cancellationToken)
    {
        if (!ExperienceCode.Create(command.Code).TryGetValue(out var code, out var invalidCode)) return invalidCode;
        var experience = await experiences.FindAsync(code, cancellationToken);
        if (experience is null) return ExperienceErrors.NotFound(code);
        if (await experiences.IsUsedByVersionsAsync(experience, cancellationToken)) return ExperienceErrors.InUse(experience.Code);
        experiences.Remove(experience);
        return Result.Success();
    }
}
