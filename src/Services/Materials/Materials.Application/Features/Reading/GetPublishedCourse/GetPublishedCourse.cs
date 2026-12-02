using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using MediatR;

namespace Materials.Application.Features.Reading.GetPublishedCourse;

public sealed record GetPublishedCourse(ExperienceCode? Experience, LanguageCode? Language, string Slug) : IRequest<Result<ReadingCourseDetail>>;
