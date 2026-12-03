using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.ContentVersions.CreateVersion;

public sealed record CreateVersionCommand(Guid ContentId, LanguageCode? Language, Guid? FromVersionId) : ICommand<Result<WrittenVersion>>;
