using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.CourseVersions.CreateCourseVersion;

public sealed record CreateCourseVersionCommand(Guid CourseId, string? Language, Guid? FromVersionId) : ICommand<Result<WrittenVersion>>;
