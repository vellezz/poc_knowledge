using Materials.Catalog.Application.Versions;

namespace Materials.Catalog.Application.Workflow;

public sealed record VersionComparison(VersionDetail Left, VersionDetail Right);
