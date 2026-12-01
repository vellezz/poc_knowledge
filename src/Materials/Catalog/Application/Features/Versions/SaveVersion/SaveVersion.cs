using Materials.Catalog.Application.Features.Workflow;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Versions;

/// <summary>Zapis szkicu wersji (<c>PUT /v1/editorial/versions/{id}</c>).</summary>
public sealed record SaveVersion(Guid VersionId, byte[] RowVersion, SaveVersionCommand Command, string UserId, EditorialGrants Grants) : IRequest<Result<SaveResult>>;
