# Kontrakt BFF ↔ rejestr mediów

Rejestr mediów (`src/Services/Media/Media.Api`) trzyma pliki redakcyjne (obrazy, audio, załączniki) w magazynie S3
(SeaweedFS), ich teksty per język (tekst alternatywny, podpis, transkrypcja) i napisy WebVTT audio. Wołają go wyłącznie
BFF-y. Serwis materiałów zna tylko kody plików (`media:<kod>`, `mediaCodes`, `photoMediaCode`); wszystko, co wymaga
materiałów i rejestru naraz, spina BFF. Projekt: `docs/superpowers/specs/2026-12-07-media-registry-design.md`.

## Kod pliku

GUID v7 zapisany w base62: zawsze 22 znaki `0-9A-Za-z` (reguła z `docs/spec/materials-domain.md`). Wartość w innym
formacie nie znajduje pliku (404 albo pozycja w `missing`).

## Zakresy i token

BFF przekazuje token użytkownika bez zmian, więc token musi mieć w `aud` także odbiorcę rejestru (`Auth:Audiences`
rejestru).

| Zakres | Do czego |
|---|---|
| `media.read` | lista, szczegóły pliku, `lookup` |
| `media.write` | wgranie, teksty, napisy (razem z `media.read`) |
| `media.delete` | usunięcie pliku (razem z `media.read`) |
| `media.access` | `resolve`: tymczasowe adresy dla czytelnika (BFF-y Mental i Fizjo) |

## Endpointy rejestru

| Endpoint | Odpowiedź |
|---|---|
| `POST /v1/media` (multipart, część `file`) | 201 `{ code, kind, contentType, sizeBytes }`, `Location: /v1/media/{code}` |
| `GET /v1/media?kind=&cursor=&limit=` | strona plików od najnowszych |
| `GET /v1/media/{code}` | plik z tekstami we wszystkich językach (`hasSubtitles` per język) |
| `DELETE /v1/media/{code}` | 204; obiekty w magazynie znikają, wydane adresy przestają działać |
| `PUT /v1/media/{code}/texts/{language}` | 204; `{ alt, caption, transcript }` (brak pola = `null`) |
| `DELETE /v1/media/{code}/texts/{language}` | 204 |
| `PUT /v1/media/{code}/texts/{language}/subtitles` (multipart, część `file`, typ `text/vtt`) | 204 |
| `DELETE /v1/media/{code}/texts/{language}/subtitles` | 204 |
| `POST /v1/media/lookup` `{ codes }` | `{ found: [{ code, kind, contentType, sizeBytes }], missing: [kod] }` |
| `POST /v1/media/resolve` `{ codes, language, purpose }` | `{ items: [{ code, kind, contentType, sizeBytes, url, expiresAt, alt, caption, transcript, subtitlesUrl }], missing }` |

- Dozwolone typy: obrazy `image/jpeg|png|webp|gif|svg+xml`, audio `audio/mpeg|mp4|aac|ogg|wav`, załączniki
  `application/pdf` i typy biurowe OOXML. Wideo nie jest przyjmowane (docelowo zewnętrzny dostawca).
- Limity: obraz 20 MB, załącznik 50 MB, audio 300 MB, napisy 2 MB; tekst alternatywny 300, podpis 500, transkrypcja
  100 000 znaków. Tekst alternatywny jest wymagany dla obrazu.
- `lookup` i `resolve`: najwyżej 500 kodów, powtórzenia liczą się raz, kod w złym formacie trafia do `missing`.
- `resolve`: `purpose` `view` (obraz i załącznik 15 min, audio 4 h) albo `download` (4 h, `Content-Disposition:
  attachment`). Teksty i `subtitlesUrl` w języku `language`; brak tekstów w tym języku → pola `null`.

## Kody błędów

| Status | `code` | Kiedy |
|---|---|---|
| 404 | `media_not_found` | nie ma pliku o tym kodzie (także usuniętego) |
| 404 | `not_found` | plik nie ma tekstów albo napisów w tym języku (usunięcie) |
| 413 | `media_too_large` | plik ponad limit swojego rodzaju |
| 422 | `unsupported_media_type` | typ spoza listy (także napisy inne niż `text/vtt`) |
| 422 | `validation_failed` (`subtitles_not_allowed` w `errors[]`) | napisy dla pliku, który nie jest audio |
| 422 | `validation_failed` (`invalid_value` w `errors[]`) | zły język, za długi tekst, brak tekstu alternatywnego obrazu, za dużo kodów |
| 409 | `concurrency_conflict` | równoległa zmiana tego samego pliku |

## Admin BFF

Trasy rejestru pod tą samą ścieżką: `/v1/media/…` (wgranie, lista, szczegóły, teksty, napisy). Problemy rejestru
przechodzą bez zmian (`DownstreamExceptionFilter`). Wgranie: limit ciała 301 MB; osobny klient bez całkowitego limitu
czasu potoku odporności (przerwanie żądania przez panel je anuluje).

Wgranie pliku i napisów jest strumieniowe na całej drodze, bo kontenery nie mają lokalnego miejsca na pliki: Admin BFF
przekazuje ciało multipart do rejestru bez parsowania, a rejestr czyta część `file` wprost z żądania (`MultipartReader`,
bez wiązania formularza) i wysyła ją do S3 wgraniem wieloczęściowym (w pamięci jedna część, 8 MB). Rozmiar rejestr liczy
w trakcie; po przekroczeniu limitu rodzaju przerywa wgranie i odpowiada 413. Napisy (do 2 MB) rejestr czyta do pamięci,
żeby poznać rozmiar przed zapisem. Brak części `file` → 422 `validation_failed`.

Sprawdzenia spinające materiały i rejestr:

| Akcja | Sprawdzenie | Odmowa |
|---|---|---|
| `POST /v1/materials/editorial/versions/{id}/transitions` i `…/course-versions/{id}/transitions` z `action: publish` | pobranie wersji, `lookup` jej `mediaCodes` | 409 `missing_media`, `codes`: brakujące kody; publikacja nie jest wołana |
| `PUT /v1/materials/editorial/persons/{code}/{language}` z `photoMediaCode` | `lookup` zdjęcia | 422 `missing_media`, `codes` |
| `DELETE /v1/media/{code}` | `GET /v1/editorial/where-used?kind=media&code=` w materiałach | 409 `media_in_use`, `usages`: pozycje „gdzie użyto”; rejestr nie jest wołany |

Inne akcje przejścia nie wołają rejestru. Usunięcie blokują wersje materiałów i kursów w stanie szkic, w recenzji,
zatwierdzona i opublikowana oraz osoby, których zdjęciem jest plik; wersje wycofane nie blokują (ich treść traci plik, a
odczyt zwraca go w `missing`). Między sprawdzeniem a akcją nie ma transakcji; okno wyścigu jest akceptowane.

Wersja z blokiem `:::video` nie przejdzie sprawdzenia przed publikacją, dopóki rejestr nie obsłuży wideo.

## BFF-y czytelnika (Mental, Fizjo)

| Trasa BFF-a | Działanie |
|---|---|
| `GET /v1/materials/contents/{contentId}/media` | szczegóły materiału z serwisu materiałów (experience BFF-a, `Accept-Language`), kody = `mediaCodes` + `photoMediaCode` autorów (bez powtórzeń), `resolve` z `purpose: view` w języku odczytanej wersji |
| `GET /v1/materials/courses/{courseId}/media` | to samo dla kursu (`mediaCodes` kursu) |
| `GET /v1/materials/contents/{contentId}/offline` | paczka z serwisu materiałów i pole `media`: `resolve` z `purpose: download` dla jej `mediaCodes` i zdjęć autorów |

- Odpowiedź tras `media` to `{ items, missing }` z rejestru. Brak kodów → `{ items: [], missing: [] }` bez wołania rejestru.
- `Cache-Control: no-store`, bez ETagu (adresy wygasają). Błąd materiałów (np. 404) przechodzi bez wołania rejestru.
- Plik brakujący w rejestrze (usunięty, wideo) jest w `missing`; aplikacja pomija go w widoku.
- Bajty plików nie przechodzą przez BFF ani serwis: aplikacja pobiera je prosto z magazynu po `url`.
