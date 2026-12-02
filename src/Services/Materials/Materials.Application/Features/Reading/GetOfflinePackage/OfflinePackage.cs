namespace Materials.Application.Features.Reading.GetOfflinePackage;

/// <summary>Paczka offline: szczegóły, wszystkie pliki do pobrania (treść i zdjęcia osób) i rozmiar podany przez panel.</summary>
public sealed record OfflinePackage(ContentDetail Content, IReadOnlyList<string> MediaCodes, long SizeBytes);
