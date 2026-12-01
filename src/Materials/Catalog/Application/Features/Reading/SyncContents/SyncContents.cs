using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Reading;

/// <summary>Synchronizacja różnicowa (<c>GET /v1/catalog/sync?since</c>).</summary>
public sealed record SyncContents(ReaderContext Reader, string? Since) : IRequest<Result<SyncResult>>;
