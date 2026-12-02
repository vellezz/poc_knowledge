using Materials.Application.Features.ContentVersions.GetVersion;

namespace Materials.Application.Features.ContentVersions.CompareVersions;

public sealed record VersionComparison(VersionDetail Left, VersionDetail Right);
