using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Search.RefreshSearchDocument;

// The subject is a content or a course: their identifiers never collide, and the document is rebuilt from whichever is published.
public sealed record RefreshSearchDocumentCommand(Guid SubjectId, LanguageCode Language) : IRequest<Result>;
