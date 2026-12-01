using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Application.Courses;

public sealed record CourseListVersion(Guid Id, string Language, int VersionNo, string State, string Title);
