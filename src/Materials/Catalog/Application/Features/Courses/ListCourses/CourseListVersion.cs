using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Application.Features.Courses;

public sealed record CourseListVersion(Guid Id, string Language, int VersionNo, string State, string Title);
