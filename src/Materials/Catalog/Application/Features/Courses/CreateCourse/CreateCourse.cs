using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Courses;

/// <summary>Nowy kurs (<c>POST /v1/editorial/courses</c>).</summary>
public sealed record CreateCourse(string? Slug) : IRequest<Result<Guid>>;
