namespace Materials.Application.Features.Reading.GetOfflinePackage;

public sealed record OfflinePackage(ContentDetail Content, IReadOnlyList<string> MediaCodes, long SizeBytes);
