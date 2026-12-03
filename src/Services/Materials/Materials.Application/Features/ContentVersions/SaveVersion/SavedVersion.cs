namespace Materials.Application.Features.ContentVersions.SaveVersion;

public sealed record SavedVersion(WrittenVersion Version, bool IsStale);
