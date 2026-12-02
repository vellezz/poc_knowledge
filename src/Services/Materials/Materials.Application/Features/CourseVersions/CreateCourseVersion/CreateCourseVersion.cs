using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.CourseVersions.CreateCourseVersion;

[RequiresScope(MaterialsScopes.ContentWrite)]
public sealed record CreateCourseVersion(Guid CourseId, LanguageCode? Language, Guid? FromVersionId) : ICommand<Result<Guid>>, IRerunnableCommand;
