using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.ContentVersions.ConfirmTranslation;

public sealed record ConfirmTranslationCommand(Guid VersionId) : ICommand;
