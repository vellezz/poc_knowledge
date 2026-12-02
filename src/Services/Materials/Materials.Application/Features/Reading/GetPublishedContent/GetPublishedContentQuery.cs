using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using MediatR;

namespace Materials.Application.Features.Reading.GetPublishedContent;

public sealed record GetPublishedContentQuery(ExperienceCode? Experience, LanguageCode? Language, string Slug) : IRequest<Result<ReadingContentDetail>>;
