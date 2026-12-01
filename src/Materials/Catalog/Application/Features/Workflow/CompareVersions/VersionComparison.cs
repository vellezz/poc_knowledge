using Materials.Catalog.Application.Features.Versions;

namespace Materials.Catalog.Application.Features.Workflow;

public sealed record VersionComparison(VersionDetail Left, VersionDetail Right);
