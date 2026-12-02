using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Versions;

/// <summary>Nowa wersja materiału: pusty szkic, kopia albo tłumaczenie (<c>POST /v1/editorial/contents/{id}/versions</c>).</summary>
public sealed record CreateVersion(Guid ContentId, string? Language, Guid? FromVersionId, string UserId) : IRequest<Result<VersionCreated>>;
