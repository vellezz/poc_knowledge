using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Search.RefreshSearchDocument;

public sealed record RefreshSearchDocumentCommand(Guid ContentId, LanguageCode Language) : IRequest<Result>;
