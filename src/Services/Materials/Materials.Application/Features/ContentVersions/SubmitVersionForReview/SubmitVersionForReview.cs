using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.ContentVersions.SubmitVersionForReview;

public sealed record SubmitVersionForReview(Guid VersionId, string? Comment) : ICommand;
