using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Courses.CreateCourse;

/// <summary>Nowy kurs (<c>POST /v1/editorial/courses</c>). Wynik to identyfikator kursu.</summary>
[RequiresScope(MaterialsScopes.ContentWrite)]
public sealed record CreateCourse(string? Slug) : ICommand<Result<Guid>>, IRerunnableCommand;
