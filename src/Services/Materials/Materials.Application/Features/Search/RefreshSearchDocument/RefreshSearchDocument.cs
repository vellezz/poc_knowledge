using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Search.RefreshSearchDocument;

[RequiresScope(MaterialsScopes.SearchReindex)]
public sealed record RefreshSearchDocument(Guid ContentId, LanguageCode Language) : IRequest<Result>;
