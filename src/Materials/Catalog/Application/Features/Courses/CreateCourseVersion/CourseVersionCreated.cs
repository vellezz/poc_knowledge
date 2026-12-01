using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Application.Features.Courses;

/// <summary>Utworzona wersja kursu: id, numer w linii języka i <c>rowVersion</c> do pierwszego zapisu.</summary>
public sealed record CourseVersionCreated(Guid Id, int VersionNo, byte[] RowVersion);
