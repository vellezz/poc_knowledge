using Materials.Domain.BuildingBlocks;
using Materials.Domain.Experiences;
using MediatR;

namespace Materials.Application.Features.Experiences.DeleteExperience;

internal sealed class DeleteExperienceHandler(IExperienceRepository experiences) : IRequestHandler<DeleteExperienceCommand, Result>
{
    public async Task<Result> Handle(DeleteExperienceCommand command, CancellationToken cancellationToken)
    {
        var experience = command.Code is { } code ? await experiences.FindAsync(code, cancellationToken) : null;
        if (experience is null) return ExperienceErrors.NotFound(command.Code);
        if (await experiences.IsUsedByVersionsAsync(experience, cancellationToken)) return ExperienceErrors.InUse(experience.Code);
        experiences.Remove(experience);
        return Result.Success();
    }
}
