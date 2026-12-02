using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using MediatR;

namespace Materials.Application.Features.Reading.GetPublishedCourse;

/// <summary>
/// Szczegóły kursu (<c>GET /v1/catalog/courses/{slug}</c>). <paramref name="Experience"/> i <paramref name="Language"/>
/// to parametry żądania jako kody (<c>null</c>: brak albo zły format); ze słownikami sprawdza je handler.
/// </summary>
[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record GetPublishedCourse(ExperienceCode? Experience, LanguageCode? Language, string Slug) : IRequest<Result<CourseDetail>>;
