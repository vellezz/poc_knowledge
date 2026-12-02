using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.ContentVersions.SubmitVersionForReview;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record SubmitVersionForReview(Guid VersionId, string? Comment) : ICommand, IRerunnableCommand;
