using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

/// <summary>
/// Zapis szkicu wersji kursu (<c>PUT /v1/editorial/course-versions/{id}</c>) przy wersji wiersza <paramref name="RowVersion"/>
/// widzianej przez klienta (<c>If-Match</c>); agregat porównuje ją przy każdym wykonaniu, więc ponowienie jest bezpieczne.
/// </summary>
[RequiresScope(MaterialsScopes.ContentWrite)]
public sealed record SaveCourseVersion(Guid VersionId, byte[] RowVersion, SaveCourseVersionCommand Command) : ICommand, IRerunnableCommand;
