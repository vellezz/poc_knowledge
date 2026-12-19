namespace Media.Api.Requests;

/// <summary>Kody plików do sprawdzenia.</summary>
/// <param name="Codes">Kody plików (22 znaki base62); kod w złym formacie trafia do <c>missing</c>.</param>
public sealed record LookupRequest(IReadOnlyList<string> Codes);

/// <summary>Kody plików, dla których czytelnik dostaje adresy.</summary>
/// <param name="Codes">Kody plików; kod w złym formacie, nieistniejący albo usunięty trafia do <c>missing</c>.</param>
/// <param name="Language">Język tekstów (alt, podpis, transkrypcja, napisy).</param>
/// <param name="Purpose"><c>view</c> (oglądanie i odtwarzanie) albo <c>download</c> (paczka offline).</param>
public sealed record ResolveRequest(IReadOnlyList<string> Codes, string Language, string Purpose);

/// <summary>Wideo, którego plik panel wyśle prosto do Vimeo.</summary>
/// <param name="FileName">Nazwa pliku; staje się też tytułem filmu.</param>
/// <param name="ContentType"><c>video/mp4</c>, <c>video/quicktime</c> albo <c>video/webm</c>.</param>
/// <param name="SizeBytes">Rozmiar pliku w bajtach.</param>
public sealed record RegisterVideoRequest(string FileName, string ContentType, long SizeBytes);

/// <summary>Teksty pliku w jednym języku.</summary>
/// <param name="Alt">Tekst alternatywny (wymagany dla obrazu, do 300 znaków).</param>
/// <param name="Caption">Podpis (do 500 znaków).</param>
/// <param name="Transcript">Transkrypcja (do 100 000 znaków).</param>
public sealed record MediaTextsRequest(string? Alt = null, string? Caption = null, string? Transcript = null);
