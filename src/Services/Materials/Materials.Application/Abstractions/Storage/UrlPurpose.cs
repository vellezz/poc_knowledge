namespace Materials.Application.Abstractions.Storage;

/// <summary>Do czego służy tymczasowy adres pliku.</summary>
public enum UrlPurpose
{
    /// <summary>Odtwarzanie lub podgląd w aplikacji (odpowiedź bez zmian nagłówków).</summary>
    Stream,

    /// <summary>Pobranie pliku na dysk: odpowiedź z nagłówkiem <c>Content-Disposition: attachment</c>.</summary>
    Download
}
