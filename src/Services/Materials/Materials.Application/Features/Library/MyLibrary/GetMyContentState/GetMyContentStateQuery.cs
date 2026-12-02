using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyContentState;

public sealed record GetMyContentStateQuery(ExperienceCode? Experience, LanguageCode? Language, Guid ContentId) : IRequest<Result<ContentStateDto>>;
