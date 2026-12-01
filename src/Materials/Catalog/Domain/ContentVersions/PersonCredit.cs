using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Domain.ContentVersions;

/// <summary>Osoba w podpisie wersji: kod ze słownika osób i rola.</summary>
public sealed record PersonCredit(string Code, PersonRole Role);
