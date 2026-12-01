namespace Materials.Catalog.Application.Features.Versions;

/// <summary>Utworzona wersja: id, numer w linii języka i <c>rowVersion</c> do pierwszego zapisu.</summary>
public sealed record VersionCreated(Guid Id, int VersionNo, byte[] RowVersion);
