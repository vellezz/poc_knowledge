using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyContinue;

public sealed record GetMyContinueQuery(ExperienceCode? Experience, LanguageCode? Language, int? Limit) : IRequest<Result<MyContentList>>;
