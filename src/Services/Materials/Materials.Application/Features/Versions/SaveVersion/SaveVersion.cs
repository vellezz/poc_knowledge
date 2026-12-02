using Materials.Application.Features.Workflow;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Versions;

/// <summary>Zapis szkicu wersji (<c>PUT /v1/editorial/versions/{id}</c>).</summary>
public sealed record SaveVersion(Guid VersionId, byte[] RowVersion, SaveVersionCommand Command, string UserId, EditorialGrants Grants) : IRequest<Result<SaveResult>>;
