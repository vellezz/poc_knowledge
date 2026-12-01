using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Versions;

/// <summary>Zapis szkicu wersji (<c>PUT /admin/versions/{id}</c>).</summary>
public sealed record SaveVersion(Guid VersionId, byte[] RowVersion, SaveVersionCommand Command, string UserId) : IRequest<Result<SaveResult>>;
