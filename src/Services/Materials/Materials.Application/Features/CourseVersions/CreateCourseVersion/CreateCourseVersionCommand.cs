using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.CourseVersions.CreateCourseVersion;

public sealed record CreateCourseVersionCommand(Guid CourseId, LanguageCode? Language, Guid? FromVersionId) : ICommand<Result<WrittenVersion>>;
