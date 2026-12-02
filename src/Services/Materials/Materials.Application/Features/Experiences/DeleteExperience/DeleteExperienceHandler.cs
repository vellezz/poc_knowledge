using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Experiences;

namespace Materials.Application.Features.Experiences.DeleteExperience;

/// <summary>Experience używane przez wersje materiałów lub kursów zostaje; regułę sprawdza odczyt repozytorium.</summary>
internal sealed class DeleteExperienceHandler(IExperienceRepository experiences) : ICommandHandler<DeleteExperience>
{
    public async Task<Result> Handle(DeleteExperience command, CancellationToken cancellationToken)
    {
        var experience = command.Code is { } code ? await experiences.FindAsync(code, cancellationToken) : null;
        if (experience is null) return ExperienceErrors.NotFound(command.Code);
        if (await experiences.IsUsedByVersionsAsync(experience, cancellationToken)) return ExperienceErrors.InUse(experience.Code);
        experiences.Remove(experience);
        return Result.Success();
    }
}
