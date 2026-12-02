using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyContentState;

[RequiresScope(MaterialsScopes.Activity)]
public sealed record GetMyContentState(ExperienceCode? Experience, LanguageCode? Language, Guid ContentId) : IRequest<Result<ContentStateDto>>;
