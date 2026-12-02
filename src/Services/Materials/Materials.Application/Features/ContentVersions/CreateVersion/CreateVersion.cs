using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.CreateVersion;

/// <summary>
/// Nowa wersja materiału: pusty szkic, kopia albo tłumaczenie (<c>POST /v1/editorial/contents/{id}/versions</c>). Wynik to
/// identyfikator wersji.
/// </summary>
[RequiresScope(MaterialsScopes.ContentWrite)]
public sealed record CreateVersion(Guid ContentId, string? Language, Guid? FromVersionId) : ICommand<Result<Guid>>, IRerunnableCommand;
