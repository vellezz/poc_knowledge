# Kontrakt BFF ↔ rejestr mediów

Rejestr mediów (`src/Services/Media/Media.Api`) trzyma pliki redakcyjne (obrazy, audio, załączniki) w magazynie wybranym
dla wdrożenia (S3, Azure Blob albo DFS), wideo w Vimeo, a także teksty per język (tekst alternatywny, podpis,
transkrypcja) i napisy WebVTT audio i wideo. Audio zależnie od wdrożenia leży w magazynie albo w Vimeo. Wołają go
wyłącznie BFF-y. Serwis materiałów zna tylko kody plików (`media:<kod>`, `mediaCodes`, `photoMediaCode`); wszystko, co wymaga
materiałów i rejestru naraz, spina BFF. Projekty:
`docs/superpowers/specs/2026-12-07-media-registry-design.md`, `docs/superpowers/specs/2026-12-19-media-providers-design.md`.

## Kod pliku

GUID v7 zapisany w base62: zawsze 22 znaki `0-9A-Za-z` (reguła z `docs/spec/materials-domain.md`). Wartość w innym
formacie nie znajduje pliku (404 albo pozycja w `missing`).

## Zakresy i token

BFF przekazuje token użytkownika bez zmian, więc token musi mieć w `aud` także odbiorcę rejestru (`Auth:Audiences`
rejestru).

| Zakres | Do czego |
|---|---|
| `media.read` | lista, szczegóły pliku, `lookup` |
| `media.write` | wgranie, rejestracja wideo, teksty, napisy (razem z `media.read`) |
| `media.delete` | usunięcie pliku (razem z `media.read`) |
| `media.access` | `resolve`: tymczasowe adresy dla czytelnika (BFF-y Mental i Fizjo) i podglądy w panelu redakcyjnym; `withBin` wymaga dodatkowo `media.read` (bez niego 403), bo kosz jest tylko dla redakcji. Obraz SVG z S3 i Azure Blob jest zawsze wydawany jako plik do zapisania (`Content-Disposition: attachment`), także w `purpose=view`: w `<img>` wyświetla się normalnie, a otwarty jako strona nie wykona skryptu |

## Endpointy rejestru

| Endpoint | Odpowiedź |
|---|---|
| `POST /v1/media?contentId=&courseId=&durationSeconds=` (multipart, część `file`) | 201 `{ code, kind, contentType, sizeBytes, status }`, `Location: /v1/media/{code}` |
| `POST /v1/media/videos?contentId=&courseId=` `{ fileName, contentType, sizeBytes, durationSeconds }` | 201 `{ code, uploadUrl }`, `Location: /v1/media/{code}` |
| `POST /v1/media/search` `{ kind, q, view, sort, language, sizeBytes, label, codes, usedCodes, cursor, limit }` | strona plików, każdy ze `status`, `alt` i `altLanguages` (języki, w których ma opis); `q` szuka w nazwie, opisie i podpisie, także bez polskich liter; `view`: `all`, `undescribed`, `unused`, `preparing`; `sort`: `newest`, `oldest`, `name`, `largest` |
| `POST /v1/media/counts` `{ kind, q, language, label, codes, usedCodes }` | `{ all, undescribed, unused, preparing, expired, bin }`: liczba plików w każdym widoku |
| `GET /v1/media/labels` | `[{ name, files }]`: etykiety w użyciu z liczbą plików (bez kosza) |
| `POST /v1/media/labels` `{ codes, add, remove }` | 204; dodaje i zdejmuje etykiety wszystkim wskazanym plikom albo żadnemu |
| `PUT /v1/media/{code}/name` `{ fileName }` | 204; rozszerzenie zostaje |
| `PUT /v1/media/{code}/rights` `{ author, source, license, rightsExpireOn }` | 204; brak pola czyści wartość; `rightsExpireOn` to dzień `rrrr-MM-dd`, ostatni, w którym plik wolno pokazywać |
| `PUT /v1/media/{code}/focal-point` `{ x, y }` | 204; punkt obrazu, który ma zostać w kadrze (ułamki 0–1 szerokości i wysokości); bez liczb punkt znika; tylko obrazy |
| `POST /v1/media/{code}/versions/{versionId}/restore` | 200 jak przy wgraniu; wcześniejsza wersja staje się plikiem, a obecny plik wersją |
| `PUT /v1/media/{code}/file?durationSeconds=` (multipart, część `file`) | 200 jak przy wgraniu; plik tego samego rodzaju pod tym samym kodem, teksty zostają, a dotychczasowy plik zostaje jako wcześniejsza wersja. Filmu nie można zastąpić; nagranie trzymane w Vimeo jest przetwarzane od nowa i do tego czasu niedostępne. Zastąpienie i przywrócenie wersji zdejmują punkt kadru (to już inne zdjęcie); przywrócone nagranie odzyskuje swój czas trwania |
| `GET /v1/media/{code}` | plik ze `status`, tekstami we wszystkich językach (`hasSubtitles` per język), `labels`, prawami, `focalPoint`, `durationSeconds` i `versions` (`id`, `fileName`, `contentType`, `sizeBytes`, `replacedAt`, `replacedBy`), od najnowszej |
| `DELETE /v1/media/{code}` | 204; plik trafia do kosza: znika z list, `lookup` i `resolve`, a obiekty w magazynie zostają |
| `POST /v1/media/bin/{code}/restore` | 204; plik wraca z kosza |
| `DELETE /v1/media/bin/{code}` | 204; plik z kosza znika na zawsze razem z wcześniejszymi wersjami, obiektami w magazynie i filmem w Vimeo |
| `PUT /v1/media/{code}/texts/{language}` | 204; `{ alt, caption, transcript }` (brak pola = `null`) |
| `DELETE /v1/media/{code}/texts/{language}` | 204 |
| `PUT /v1/media/{code}/texts/{language}/subtitles` (multipart, część `file`, typ `text/vtt`) | 204 |
| `DELETE /v1/media/{code}/texts/{language}/subtitles` | 204 |
| `POST /v1/media/lookup` `{ codes }` | `{ found: [{ code, kind, contentType, sizeBytes, status }], missing: [kod] }` |
| `POST /v1/media/resolve` `{ codes, language, purpose, withBin }` | `{ items: [{ code, kind, contentType, sizeBytes, url, expiresAt, alt, caption, transcript, subtitlesUrl, focalPoint }], missing }`; `withBin` dołącza pliki z kosza (podglądy w panelu) |
| `GET`, `HEAD /v1/media/content/{klucz}?purpose=&expires=&signature=` | bajty pliku z DFS, bez tokenu (uprawnieniem jest podpis); przy innym magazynie 404 |

- Dozwolone typy: obrazy `image/jpeg|png|webp|gif|svg+xml`, audio `audio/mpeg|mp4|aac|ogg|wav`, załączniki
  `application/pdf` i typy biurowe OOXML; wideo `video/mp4|quicktime|webm`, tylko przez `POST /v1/media/videos`.
- Limity: obraz 20 MB, załącznik 50 MB, audio 300 MB, wideo `Vimeo:MaxVideoBytes` (domyślnie 5 GB), napisy 2 MB; tekst alternatywny 300, podpis 500, transkrypcja
  100 000 znaków. Tekst alternatywny jest wymagany dla obrazu.
- Widoki listy (`view`): `all`, `undescribed`, `unused`, `preparing`, `expired` (dzień `rightsExpireOn` minął) i `bin` (kosz;
  pozycje mają `deletedAt` i `deletedBy`). Pozycja listy ma też `labels`, `rightsExpireOn` i `durationSeconds`.
- Etykieta: 1–40 znaków, bez przecinka; rejestr przycina ją, skleja odstępy i zamienia na małe litery. Plik ma najwyżej 20
  etykiet. Autor do 200, źródło do 500, licencja do 100 znaków.
- `durationSeconds` podaje ten, kto wgrywa (panel czyta długość w przeglądarce); rejestr zapisuje ją tylko nagraniom i
  filmom i jej nie sprawdza.
- Wcześniejsze wersje: plik trzyma 10 ostatnich; starsze znikają z magazynu przy kolejnym zastąpieniu. Film nie ma wersji.
- Kosz: rejestr niczego z niego sam nie usuwa. Adresy wydane przed przeniesieniem do kosza działają do końca swojej
  ważności, bo obiekt zostaje w magazynie. Po wygaśnięciu praw rejestr nadal wydaje adresy: `expired` jest informacją dla
  redakcji, a nie blokadą.
- `lookup` i `resolve`: najwyżej 500 kodów, powtórzenia liczą się raz, kod w złym formacie trafia do `missing`.
- `contentId` albo `courseId` (GUID) wskazuje katalog pliku w magazynie: `materials/{contentId}/…`, `courses/{courseId}/…`,
  a bez nich `shared/{rok}/{miesiąc}/…`. Oba naraz → 422. Rejestr nie sprawdza, czy materiał istnieje. Nazwa obiektu to
  oczyszczona nazwa pliku i jego kod, np. `oddech-4-7-8-2oWtZKk4FOd1qicROYSEI3.png`. Katalog mówi, gdzie plik wgrano, a nie gdzie
  go użyto.
- `resolve`: `purpose` `view` (obraz i załącznik 15 min, audio 4 h) albo `download` (4 h, `Content-Disposition:
  attachment`). Dla plików z Vimeo czas ważności podaje Vimeo. Teksty i `subtitlesUrl` w języku `language`; brak tekstów w tym języku → pola `null`.

## Stan pliku

| `status` | Znaczenie |
|---|---|
| `ready` | plik da się wydać czytelnikowi; plik z magazynu jest taki od razu |
| `pending` | audio czeka na konwersję do Vimeo |
| `uploading` | wideo albo audio jest wysyłane do Vimeo |
| `processing` | Vimeo przetwarza film |
| `failed` | konwersja albo Vimeo odmówiły; pozycję trzeba usunąć i wgrać ponownie |

Stan zmienia `Media.Worker`. Panel odczytuje go z `GET /v1/media/{code}`.

**Wideo.** Panel rejestruje plik (`POST /v1/media/videos`), a potem wysyła go protokołem tus prosto na `uploadUrl` w Vimeo,
bez tokenu; plik nie przechodzi przez BFF ani rejestr. Wideo, którego plik nie dotarł w czasie `Vimeo:AbandonedUploadAfter`
(domyślnie doba), znika z rejestru.

**Audio** wgrywa się zawsze przez `POST /v1/media`. `Audio:Provider` rejestru decyduje, co dalej: `Storage` zostawia plik w
magazynie, `Vimeo` robi z niego film z czarnym obrazem, a wgrany plik zostaje w magazynie, bo z niego wcześniejsza wersja trafia do Vimeo ponownie po przywróceniu. Zmiana ustawienia dotyczy nowych plików.

## Co dostaje czytelnik

| Plik | `view` | `download` (offline) |
|---|---|---|
| obraz, załącznik, audio w magazynie | plik z magazynu | plik z magazynu |
| audio w Vimeo | HLS | MP4, najmniejszy |
| wideo | HLS | MP4, najwyżej `Vimeo:DownloadMaxHeight` |

`contentType` i `sizeBytes` opisują to, co jest pod `url`: dla HLS typ to `application/vnd.apple.mpegurl`, a `sizeBytes`
jest `null`. Napisy (`subtitlesUrl`) zawsze pochodzą z magazynu. Plik inny niż `ready` i plik, dla którego Vimeo nie dało
adresu, jest w `missing`.

## Kody błędów

| Status | `code` | Kiedy |
|---|---|---|
| 404 | `media_not_found` | nie ma pliku o tym kodzie (także gdy leży w koszu); przy trasach kosza: pliku nie ma w koszu |
| 404 | `not_found` | plik nie ma wcześniejszej wersji o tym `versionId` |
| 403 | `forbidden` | zły podpis albo czas adresu pliku z DFS |
| 404 | `not_found` | plik nie ma tekstów albo napisów w tym języku (usunięcie) |
| 413 | `media_too_large` | plik ponad limit swojego rodzaju |
| 422 | `unsupported_media_type` | typ spoza listy (także napisy inne niż `text/vtt`); przy zastępowaniu także plik innego rodzaju albo film |
| 422 | `video_not_supported` | wideo, gdy wdrożenie nie ma tokenu Vimeo |
| 422 | `validation_failed` (`subtitles_not_allowed` w `errors[]`) | napisy dla pliku, który nie jest audio ani wideo |
| 422 | `validation_failed` (`invalid_value` w `errors[]`) | zły język, za długi tekst, brak tekstu alternatywnego obrazu, za dużo kodów, zła etykieta albo ponad 20 etykiet, punkt kadru spoza 0–1 albo dla pliku, który nie jest obrazem |
| 409 | `concurrency_conflict` | równoległa zmiana tego samego pliku, także samych etykiet albo tekstów (w tym ta sama etykieta dodana jednocześnie przez dwie osoby) |
| 503 | `retry_later` | Vimeo nie przyjmuje teraz filmów (rejestracja wideo) |

## Admin BFF

Trasy rejestru pod tą samą ścieżką: `/v1/media/…` (wgranie, rejestracja wideo, lista, szczegóły, teksty, napisy, etykiety, prawa,
punkt kadru, wcześniejsze wersje, kosz, `resolve`;
`contentId` i `courseId` przechodzą dalej). `resolve` służy podglądom w panelu, więc każdy użytkownik redakcji potrzebuje
zakresu `media.access`. Adresy plików z DFS prowadzą przez `GET`, `HEAD /v1/media/content/{klucz}` Admin BFF, na tych samych
zasadach co w BFF-ach czytelnika (`PublicBaseUrl`, bez tokenu). Panel działa w przeglądarce z innej domeny: dopuszcza ją
`Cors:AllowedOrigins`. Problemy rejestru
przechodzą bez zmian (`DownstreamExceptionFilter`). Wgranie: limit ciała 301 MB; osobny klient bez całkowitego limitu
czasu potoku odporności (przerwanie żądania przez panel je anuluje).

Wgranie pliku i napisów jest strumieniowe na całej drodze, bo kontenery nie mają lokalnego miejsca na pliki: Admin BFF
przekazuje ciało multipart do rejestru bez parsowania, a rejestr czyta część `file` wprost z żądania (`MultipartReader`,
bez wiązania formularza) i wysyła ją do magazynu (S3 i Blob częściami, w pamięci jedna, 8 MB; DFS do pliku
tymczasowego, potem zmiana nazwy). Rozmiar rejestr liczy
w trakcie; po przekroczeniu limitu rodzaju przerywa wgranie i odpowiada 413. Napisy (do 2 MB) rejestr czyta do pamięci,
żeby poznać rozmiar przed zapisem. Brak części `file` → 422 `validation_failed`.

Lista ma w BFF-ie postać `GET /v1/media?kind=&q=&view=&sort=&language=&sizeBytes=&contentId=&label=&cursor=&limit=`, a liczby
`GET /v1/media/counts?kind=&q=&language=&contentId=&label=`. Które pliki są używane, wie tylko serwis materiałów, więc BFF pyta go o
kody (`where-used/media`) i przekazuje je rejestrowi jako `usedCodes`, a przy `contentId` jako `codes`. Duplikatu panel szuka
przed wgraniem po `kind` i dokładnym `sizeBytes`.

Sprawdzenia spinające materiały i rejestr:

| Akcja | Sprawdzenie | Odmowa |
|---|---|---|
| `POST /v1/materials/editorial/versions/{id}/transitions` i `…/course-versions/{id}/transitions` z `action: publish` | pobranie wersji, `lookup` jej `mediaCodes` | 409 `missing_media`, `codes`: brakujące kody; inaczej 409 `media_not_ready`, `codes`: pliki inne niż `ready`; publikacja nie jest wołana |
| `PUT /v1/materials/editorial/persons/{code}/{language}` z `photoMediaCode` | `lookup` zdjęcia | 422 `missing_media`, `codes` |
| `DELETE /v1/media/{code}` | `GET /v1/editorial/where-used?kind=media&code=` w materiałach | 409 `media_in_use`, `usages`: pozycje „gdzie użyto”; rejestr nie jest wołany. Do kosza trafia więc tylko plik, którego nic nie używa |

Inne akcje przejścia nie wołają rejestru. Usunięcie blokują wersje materiałów i kursów w stanie szkic, w recenzji,
zatwierdzona i opublikowana oraz osoby, których zdjęciem jest plik; wersje wycofane nie blokują (ich treść traci plik, a
odczyt zwraca go w `missing`). Między sprawdzeniem a akcją nie ma transakcji; okno wyścigu jest akceptowane.

## BFF-y czytelnika (Mental, Fizjo)

| Trasa BFF-a | Działanie |
|---|---|
| `GET /v1/materials/contents/{contentId}/media` | szczegóły materiału z serwisu materiałów (experience BFF-a, `Accept-Language`), kody = `mediaCodes` + `photoMediaCode` autorów (bez powtórzeń), `resolve` z `purpose: view` w języku odczytanej wersji |
| `GET /v1/materials/courses/{courseId}/media` | to samo dla kursu (`mediaCodes` kursu) |

- Odpowiedź tras `media` to `{ items, missing }` z rejestru. Brak kodów → `{ items: [], missing: [] }` bez wołania rejestru.
- `Cache-Control: no-store`, bez ETagu (adresy wygasają). Błąd materiałów (np. 404) przechodzi bez wołania rejestru.
- Plik usunięty albo jeszcze niegotowy jest w `missing`; aplikacja pomija go w widoku.
- Przy S3, Azure Blob i Vimeo bajty nie przechodzą przez BFF ani serwis: aplikacja pobiera je po `url` prosto od dostawcy.
- DFS nie jest dostępny z zewnątrz, więc ruch idzie aplikacja → BFF → rejestr → DFS. Rejestr wydaje adres względny, a BFF
  robi z niego bezwzględny ze swoim `PublicBaseUrl` (pusty: adres żądania). Trasa BFF-a `GET`, `HEAD /v1/media/content/{klucz}`
  nie wymaga tokenu, przekazuje `Range` i nagłówki warunkowe i niczego nie buforuje (200, 206, 304, 403, 404, 416).
