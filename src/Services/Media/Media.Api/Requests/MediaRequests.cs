namespace Media.Api.Requests;

/// <summary>Kody plików do sprawdzenia.</summary>
/// <param name="Codes">Kody plików (22 znaki base62); kod w złym formacie trafia do <c>missing</c>.</param>
public sealed record LookupRequest(IReadOnlyList<string> Codes);

/// <summary>Czego szukać na liście plików.</summary>
/// <param name="Kind"><c>image</c>, <c>audio</c>, <c>attachment</c> albo <c>video</c>; bez niego wszystkie.</param>
/// <param name="Q">Słowa z nazwy, opisu albo podpisu; także bez polskich liter.</param>
/// <param name="View"><c>all</c>, <c>undescribed</c> (obrazy bez opisu), <c>unused</c> (spoza <c>usedCodes</c>) albo <c>preparing</c> (jeszcze niegotowe).</param>
/// <param name="Sort"><c>newest</c>, <c>oldest</c>, <c>name</c> albo <c>largest</c>.</param>
/// <param name="Language">Język opisów, domyślnie <c>pl</c>.</param>
/// <param name="SizeBytes">Dokładny rozmiar; tak panel znajduje plik, który już jest w rejestrze.</param>
/// <param name="Codes">Tylko te pliki.</param>
/// <param name="UsedCodes">Pliki używane w materiałach; rejestr sam tego nie wie.</param>
/// <param name="Cursor">Miejsce, od którego czytać dalej.</param>
/// <param name="Limit">Liczba plików na stronie.</param>
public sealed record SearchMediaRequest(
    string? Kind = null, string? Q = null, string? View = null, string? Sort = null, string? Language = null, long? SizeBytes = null,
    IReadOnlyList<string>? Codes = null, IReadOnlyList<string>? UsedCodes = null, string? Cursor = null, int? Limit = null);

/// <summary>Które pliki policzyć; pola jak przy szukaniu.</summary>
public sealed record CountMediaRequest(
    string? Kind = null, string? Q = null, string? Language = null, IReadOnlyList<string>? Codes = null, IReadOnlyList<string>? UsedCodes = null);

/// <param name="FileName">Nowa nazwa, z rozszerzeniem albo bez.</param>
public sealed record RenameMediaRequest(string FileName);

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
