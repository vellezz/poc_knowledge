using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyContinue;

[RequiresScope(MaterialsScopes.Activity)]
public sealed record GetMyContinue(ExperienceCode? Experience, LanguageCode? Language, int? Limit) : IRequest<Result<MyContentList>>;
