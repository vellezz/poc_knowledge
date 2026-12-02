using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyHistory;

[RequiresScope(MaterialsScopes.Activity)]
public sealed record GetMyHistory(ExperienceCode? Experience, LanguageCode? Language, string? Status, string? Cursor, int? Limit) : IRequest<Result<MyContentPage>>;
