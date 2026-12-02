namespace Materials.Domain.Common;

public sealed record VersionLine(VersionNo? HighestVersionNo, bool HasOpenVersion);
