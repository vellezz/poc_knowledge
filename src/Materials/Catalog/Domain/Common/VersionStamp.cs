namespace Materials.Catalog.Domain.Common;

/// <summary>Stan wiersza wersji po zatwierdzonej zmianie: znacznik współbieżności i czas publikacji.</summary>
public sealed record VersionStamp(byte[] RowVersion, DateTimeOffset? PublishedAt);
