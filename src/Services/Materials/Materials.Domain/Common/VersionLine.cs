namespace Materials.Domain.Common;

/// <summary>Stan linii wersji (rodzic + język) potrzebny do założenia nowego szkicu: najwyższy numer i czy jest wersja otwarta.</summary>
public sealed record VersionLine(VersionNo? HighestVersionNo, bool HasOpenVersion);
