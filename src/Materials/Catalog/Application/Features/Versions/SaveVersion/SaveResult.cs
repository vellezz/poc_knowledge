namespace Materials.Catalog.Application.Features.Versions;

/// <summary>Wynik udanego zapisu szkicu: nowy <c>rowVersion</c>, markdown z dopisanymi id i nieaktualność (D7).</summary>
public sealed record SaveResult(byte[] RowVersion, string BodyMarkdown, bool IsStale);
