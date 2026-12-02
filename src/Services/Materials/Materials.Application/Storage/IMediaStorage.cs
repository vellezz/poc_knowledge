namespace Materials.Application.Storage;

/// <summary>
/// Magazyn plików multimedialnych. Aplikacja pobiera pliki wprost z magazynu spod podpisanego adresu tylko do odczytu
/// (serwisy nie przesyłają treści plików). Port nie zna żadnego SDK; implementacja S3 działa na SeaweedFS, a druga
/// (Azure Blob, SAS) może pojawić się później jako kolejna klasa tego samego interfejsu.
/// </summary>
public interface IMediaStorage
{
    /// <summary>
    /// Zapisuje plik pod kluczem (istniejący klucz zostaje nadpisany).
    /// </summary>
    /// <remarks>Strumień musi mieć znaną długość (np. być przeszukiwalny).</remarks>
    Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct);

    /// <summary>
    /// Wydaje podpisany adres tylko do odczytu, ważny <paramref name="validFor"/>, liczony dla adresu publicznego magazynu.
    /// </summary>
    Task<Uri> GetTemporaryUrlAsync(string key, TimeSpan validFor, UrlPurpose purpose, CancellationToken ct);

    /// <summary>Usuwa plik; brak pliku nie jest błędem.</summary>
    Task DeleteAsync(string key, CancellationToken ct);
}
