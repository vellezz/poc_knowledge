namespace Materials.Catalog.Application.Versions;

/// <summary>Wynik udanego zapisu szkicu: nowy <c>rowVersion</c>, markdown z dopisanymi id i nieaktualność (D7).</summary>
public sealed record SaveResult(byte[] RowVersion, string BodyMarkdown, bool IsStale);

/// <summary>Utworzona wersja: id, numer w linii języka i <c>rowVersion</c> do pierwszego zapisu.</summary>
public sealed record VersionCreated(Guid Id, int VersionNo, byte[] RowVersion);
