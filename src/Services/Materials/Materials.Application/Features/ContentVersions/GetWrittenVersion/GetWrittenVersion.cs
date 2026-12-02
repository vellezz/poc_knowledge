using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.ContentVersions.GetWrittenVersion;

/// <summary>
/// Wersja materiału tak, jak zapisała ją komenda tego samego żądania (odpowiedź zapisu, utworzenia i operacji obiegu):
/// <c>rowVersion</c> nadany przez bazę temu zapisowi, nigdy późniejszemu zapisowi kogoś innego, i bez 404, gdy materiał
/// usunięto tuż po zatwierdzeniu.
/// </summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetWrittenVersion(Guid VersionId) : IRequest<Result<WrittenVersion>>;
