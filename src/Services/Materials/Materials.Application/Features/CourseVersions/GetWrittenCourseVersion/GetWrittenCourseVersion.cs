using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.CourseVersions.GetWrittenCourseVersion;

/// <summary>Wersja kursu tak, jak zapisała ją komenda tego samego żądania (jak <c>GetWrittenVersion</c> dla materiału).</summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetWrittenCourseVersion(Guid VersionId) : IRequest<Result<WrittenCourseVersion>>;
