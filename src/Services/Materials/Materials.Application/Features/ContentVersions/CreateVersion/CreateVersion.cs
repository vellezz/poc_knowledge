using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.ContentVersions.CreateVersion;

/// <summary>
/// Nowa wersja materiału: pusty szkic, kopia albo tłumaczenie (<c>POST /v1/editorial/contents/{id}/versions</c>). Wynik to
/// identyfikator wersji.
/// </summary>
[RequiresScope(MaterialsScopes.ContentWrite)]
public sealed record CreateVersion(Guid ContentId, LanguageCode? Language, Guid? FromVersionId) : ICommand<Result<Guid>>, IRerunnableCommand;
