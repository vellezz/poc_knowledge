using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.ContentVersions.CreateVersion;

[RequiresScope(MaterialsScopes.ContentWrite)]
public sealed record CreateVersion(Guid ContentId, LanguageCode? Language, Guid? FromVersionId) : ICommand<Result<Guid>>, IRerunnableCommand;
