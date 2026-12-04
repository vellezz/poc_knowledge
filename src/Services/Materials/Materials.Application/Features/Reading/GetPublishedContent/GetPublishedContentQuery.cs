using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using MediatR;

namespace Materials.Application.Features.Reading.GetPublishedContent;

public sealed record GetPublishedContentQuery(string? Experience, string? Language, string Slug) : IRequest<Result<ReadingContentDetail>>;
