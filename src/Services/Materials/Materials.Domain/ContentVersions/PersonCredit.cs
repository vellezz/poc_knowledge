using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Domain.ContentVersions;

/// <summary>Osoba w podpisie wersji: kod ze słownika osób i rola.</summary>
public sealed record PersonCredit(string Code, PersonRole Role);
