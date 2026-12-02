using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

/// <summary>
/// Zapis szkicu wersji materiału (<c>PUT /v1/editorial/versions/{id}</c>) przy wersji wiersza <paramref name="RowVersion"/>
/// widzianej przez klienta (<c>If-Match</c>). Ponowienie po przegranej współbieżności jest bezpieczne: agregat porównuje
/// <c>If-Match</c> z bieżącą wersją wiersza przy każdym wykonaniu.
/// </summary>
[RequiresScope(MaterialsScopes.ContentWrite)]
public sealed record SaveVersion(Guid VersionId, byte[] RowVersion, SaveVersionCommand Command) : ICommand, IRerunnableCommand;
