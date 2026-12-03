using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.SubmitVersionForReview;

public sealed record SubmitVersionForReviewCommand(Guid VersionId, string? Comment) : ICommand<Result<WrittenVersion>>;
