using Materials.Application.Editorial;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

public sealed record SavedVersion(WrittenVersion Version, string BodyMarkdown, bool IsStale);
