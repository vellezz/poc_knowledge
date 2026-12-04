namespace Materials.Application.Features.Reading.GetOfflinePackage;

public sealed record OfflinePackage(ReadingContentDetail Content, IReadOnlyList<string> MediaCodes, long SizeBytes);
