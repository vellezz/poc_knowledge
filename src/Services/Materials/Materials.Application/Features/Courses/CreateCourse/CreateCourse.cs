using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Courses;

/// <summary>Nowy kurs (<c>POST /v1/editorial/courses</c>).</summary>
public sealed record CreateCourse(string? Slug) : IRequest<Result<Guid>>;
