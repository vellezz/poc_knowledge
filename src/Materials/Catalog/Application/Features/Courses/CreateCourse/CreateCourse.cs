using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Courses;

/// <summary>Nowy kurs (<c>POST /admin/courses</c>).</summary>
public sealed record CreateCourse(string? Slug) : IRequest<Result<Guid>>;
