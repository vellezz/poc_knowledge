namespace Media.Api.Requests;

/// <summary>Kody plików do sprawdzenia.</summary>
/// <param name="Codes">Kody plików (22 znaki base62); kod w złym formacie trafia do <c>missing</c>.</param>
public sealed record LookupRequest(IReadOnlyList<string> Codes);

/// <summary>Czego szukać na liście plików.</summary>
/// <param name="Kind"><c>image</c>, <c>audio</c>, <c>attachment</c> albo <c>video</c>; bez niego wszystkie.</param>
/// <param name="Q">Słowa z nazwy, opisu albo podpisu; także bez polskich liter.</param>
/// <param name="View"><c>all</c>, <c>undescribed</c> (obrazy bez opisu), <c>unused</c> (spoza <c>usedCodes</c>), <c>preparing</c> (jeszcze niegotowe), <c>expired</c> (po terminie praw) albo <c>bin</c> (kosz).</param>
/// <param name="Label">Tylko pliki z tą etykietą.</param>
/// <param name="Sort"><c>newest</c>, <c>oldest</c>, <c>name</c> albo <c>largest</c>.</param>
/// <param name="Language">Język opisów, domyślnie <c>pl</c>.</param>
/// <param name="SizeBytes">Dokładny rozmiar; tak panel znajduje plik, który już jest w rejestrze.</param>
/// <param name="Codes">Tylko te pliki.</param>
/// <param name="UsedCodes">Pliki używane w materiałach; rejestr sam tego nie wie.</param>
/// <param name="Cursor">Miejsce, od którego czytać dalej.</param>
/// <param name="Limit">Liczba plików na stronie.</param>
public sealed record SearchMediaRequest(
    string? Kind = null, string? Q = null, string? View = null, string? Sort = null, string? Language = null, long? SizeBytes = null,
    IReadOnlyList<string>? Codes = null, IReadOnlyList<string>? UsedCodes = null, string? Cursor = null, int? Limit = null, string? Label = null);

/// <summary>Które pliki policzyć; pola jak przy szukaniu.</summary>
public sealed record CountMediaRequest(
    string? Kind = null, string? Q = null, string? Language = null, IReadOnlyList<string>? Codes = null, IReadOnlyList<string>? UsedCodes = null,
    string? Label = null);

/// <param name="FileName">Nowa nazwa, z rozszerzeniem albo bez.</param>
public sealed record RenameMediaRequest(string FileName);

/// <summary>Kody plików, dla których czytelnik dostaje adresy.</summary>
/// <param name="Codes">Kody plików; kod w złym formacie, nieistniejący albo usunięty trafia do <c>missing</c>.</param>
/// <param name="Language">Język tekstów (alt, podpis, transkrypcja, napisy).</param>
/// <param name="Purpose"><c>view</c> (oglądanie i odtwarzanie) albo <c>download</c> (paczka offline).</param>
/// <param name="WithBin">Także pliki z kosza; tylko dla panelu redakcji.</param>
public sealed record ResolveRequest(IReadOnlyList<string> Codes, string Language, string Purpose, bool WithBin = false);

/// <summary>Wideo, którego plik panel wyśle prosto do Vimeo.</summary>
/// <param name="FileName">Nazwa pliku; staje się też tytułem filmu.</param>
/// <param name="ContentType"><c>video/mp4</c>, <c>video/quicktime</c> albo <c>video/webm</c>.</param>
/// <param name="SizeBytes">Rozmiar pliku w bajtach.</param>
/// <param name="DurationSeconds">Długość filmu zmierzona w przeglądarce.</param>
public sealed record RegisterVideoRequest(string FileName, string ContentType, long SizeBytes, int? DurationSeconds = null);

/// <summary>Zmiana etykiet wielu plików naraz.</summary>
/// <param name="Codes">Kody plików (najwyżej 500).</param>
/// <param name="Add">Etykiety do dodania (do 40 znaków, bez przecinka; wielkość liter bez znaczenia).</param>
/// <param name="Remove">Etykiety do zdjęcia.</param>
public sealed record ChangeLabelsRequest(IReadOnlyList<string> Codes, IReadOnlyList<string>? Add = null, IReadOnlyList<string>? Remove = null);

/// <summary>Prawa do pliku; puste pole czyści wartość.</summary>
/// <param name="Author">Autor zdjęcia albo nagrania (do 200 znaków).</param>
/// <param name="Source">Skąd pochodzi plik (do 500 znaków).</param>
/// <param name="License">Licencja (do 100 znaków).</param>
/// <param name="RightsExpireOn">Ostatni dzień, w którym plik wolno pokazywać.</param>
public sealed record MediaRightsRequest(string? Author = null, string? Source = null, string? License = null, DateOnly? RightsExpireOn = null);

/// <summary>Punkt skupienia obrazu: ułamki szerokości i wysokości od 0 do 1.</summary>
public sealed record FocalPointRequest(double? X = null, double? Y = null);

/// <summary>Teksty pliku w jednym języku.</summary>
/// <param name="Alt">Tekst alternatywny (wymagany dla obrazu, do 300 znaków).</param>
/// <param name="Caption">Podpis (do 500 znaków).</param>
/// <param name="Transcript">Transkrypcja (do 100 000 znaków).</param>
public sealed record MediaTextsRequest(string? Alt = null, string? Caption = null, string? Transcript = null);
