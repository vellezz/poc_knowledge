namespace Materials.Catalog.Domain.Common;

/// <summary>Wersja, która była opublikowana i została zdjęta operacją zbiorczą (usunięcie rodzica): identyfikator i język.</summary>
public sealed record PublishedVersion<TId>(TId Id, LanguageCode Language)
    where TId : struct;
