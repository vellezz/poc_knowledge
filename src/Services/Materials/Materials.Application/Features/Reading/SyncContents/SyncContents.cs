using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading.SyncContents;

/// <summary>Synchronizacja różnicowa (<c>GET /v1/catalog/sync?since</c>).</summary>
public sealed record SyncContents(ReaderContext Reader, string? Since) : IRequest<Result<SyncResult>>;
