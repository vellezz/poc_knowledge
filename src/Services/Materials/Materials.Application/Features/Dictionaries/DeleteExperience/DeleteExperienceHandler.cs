using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Experiences;

namespace Materials.Application.Features.Dictionaries;

internal sealed class DeleteExperienceHandler(IExperienceRepository experiences) : ICommandHandler<DeleteExperience>
{
    public async Task<Result> Handle(DeleteExperience command, CancellationToken cancellationToken)
    {
        var experience = await experiences.FindAsync(command.Code, cancellationToken);
        if (experience is null) return ExperienceErrors.NotFound(command.Code);
        var deletion = experience.Delete(await experiences.IsUsedByVersionsAsync(experience, cancellationToken));
        if (deletion.IsSuccess) experiences.Remove(experience);
        return deletion;
    }
}
