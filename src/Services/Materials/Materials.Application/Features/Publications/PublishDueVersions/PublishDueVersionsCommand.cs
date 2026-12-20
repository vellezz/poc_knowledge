using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Publications.PublishDueVersions;

/// <summary>Publishes the approved versions whose planned time has come, at most <paramref name="AtMost"/> of each kind.</summary>
public sealed record PublishDueVersionsCommand(int AtMost) : ICommand<Result<DuePublications>>;

public sealed record DuePublications(int Published, int GivenUp);
