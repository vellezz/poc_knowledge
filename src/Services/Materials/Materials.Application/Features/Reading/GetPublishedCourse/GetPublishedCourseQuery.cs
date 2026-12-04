using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using MediatR;

namespace Materials.Application.Features.Reading.GetPublishedCourse;

public sealed record GetPublishedCourseQuery(string? Experience, string? Language, string Slug) : IRequest<Result<ReadingCourseDetail>>;
