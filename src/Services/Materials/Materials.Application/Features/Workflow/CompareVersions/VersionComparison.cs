using Materials.Application.Features.Versions;

namespace Materials.Application.Features.Workflow;

public sealed record VersionComparison(VersionDetail Left, VersionDetail Right);
