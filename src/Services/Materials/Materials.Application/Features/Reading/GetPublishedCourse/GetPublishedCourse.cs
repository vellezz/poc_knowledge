using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading.GetPublishedCourse;

/// <summary>
/// Szczegóły kursu (<c>GET /v1/catalog/courses/{slug}</c>). <paramref name="Experience"/> i <paramref name="Language"/>
/// to parametry żądania, jakie przyszły; sprawdza je handler.
/// </summary>
[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record GetPublishedCourse(string? Experience, string? Language, string Slug) : IRequest<Result<CourseDetail>>;
