# Rejestr mediów — projekt

Data: 2026-12-07. Stan: do zatwierdzenia.

## Po co

Materiały i kursy wskazują pliki wyłącznie kodem (`media:<id>`, `:::video{media=…}`, `photoMediaCode` osoby), ale nikt
tych plików nie przechowuje ani nie wydaje do nich adresów. Materiał bez obrazów, nagrań i plików do pobrania nie ma
sensu. Rejestr mediów to osobny serwis opisany w `docs/spec/materials-domain.md` (`:60-133`, `:213-219`, `:327`, `:559`,
`:662`), którego dotąd nie zbudowano.

## Cele (zakres A)

- Redaktor wgrywa plik przez panel (Admin BFF) i dostaje kod, którego używa w treści.
- Rejestr trzyma dla pliku teksty per język: tekst alternatywny, podpis, transkrypcję, oraz plik napisów (WebVTT) per język.
- BFF czytelnika (Mental, Fizjo) dostaje dla kodów plików materiału tymczasowe, podpisane adresy i teksty w języku
  czytelnika; aplikacja pobiera lub odtwarza plik prosto z magazynu.
- Admin BFF nie pozwala opublikować wersji materiału ani kursu, która wskazuje nieistniejący plik, i nie pozwala usunąć
  pliku, którego używa jakakolwiek wersja.

## Poza zakresem

- Wideo. Docelowo rejestr obsłuży je przez zewnętrznego dostawcę (np. Vimeo) zamiast S3, jako kolejny rodzaj pliku z
  własnym magazynem; teraz tego nie robimy i rejestr nie przyjmuje wideo. Kod z bloku `:::video{media=…}` pozostaje kodem
  rejestru i jest w `mediaCodes`, więc do czasu dodania dostawcy wersja z blokiem `:::video` nie przejdzie sprawdzenia
  przed publikacją (409 `missing_media`).
- Warianty rozmiaru obrazów (zakres B). Kontrakt z BFF-ami ma pozwolić dołożyć je później bez zmiany tego, co dostaje aplikacja (pole adresu zostaje, dochodzą pola wariantów).
- Wgrywanie przez podpisany adres PUT prosto do magazynu (wybrano wgrywanie przez serwis).
- Liczenie rozmiaru paczki offline z rozmiarów plików (`OfflineSizeBytes` zostaje wpisywany przez redakcję).
- Pliki użytkowników i kontrola dostępu przy każdym pobraniu (`:133`).
- Zdarzenia integracyjne rejestru (nikt ich dziś nie konsumuje).
- Azure Blob: tylko zachowany interfejs magazynu; implementacja S3 (SeaweedFS).

## Antycele

- Bajty plików przy odczycie przez BFF albo serwis (audio przez BFF trzyma połączenie przez całe odtwarzanie, `:99-111`).
- Serwisy domenowe wołające się nawzajem; wszystko, co wymaga materiałów i rejestru naraz, spina BFF.
- Serwis materiałów znający adresy plików; zna wyłącznie kody.
- Wspólna biblioteka kodu między serwisami albo BFF-ami.

## Ograniczenia (obowiązują jak w serwisie materiałów)

- .NET 10, MVC (kontrolery z blokami, bez `=>`), EF Core, SQL Server w READ COMMITTED (bez RCSI), bez Redis.
- Układ clean architecture jak `src/Services/Materials`: `Media.Domain`, `Media.Application`, `Media.Infrastructure`,
  `Media.Api`, w `src/Services/Media/`; testy w `tests/Media.*`; testy architektury jak dla materiałów.
- Nazwy w bazie według konwencji z `org-stack-and-db-naming` (prefiks tabeli w kolumnach, jak `contx_`, `covex_`).
- Value objecty zamiast gołych stringów (kod pliku, język, typ treści), płaskie strażniki, nazwane błędy, `Result`.
- ProblemDetails bez dopisywania kodu ze statusu do błędów frameworka; błędy przypadków użycia mają `code`.
- Odporność wbudowana: `AddStandardResilienceHandler` w klientach BFF, retry EF. Health: `/health` (liveness),
  `/healthz` (readiness: baza i magazyn).
- Każdy BFF samodzielny; klient serwisu generowany Refitterem z dokumentu OpenAPI serwisu.
- Commity bez wzmianek o AI.

## Podejścia

1. **Osobny serwis w tym repo, w układzie materiałów** — wybrane. Zgodny ze spec (osobny serwis, wspólny rejestr) i z
   układem template'u; osobne wdrażanie i skalowanie. Koszt: szkielet czterech projektów, testy, OpenAPI, klient w trzech BFF-ach.
2. Osobny serwis w jednym projekcie — mniej plików, ale łamie przyjęty układ i odstaje od materiałów.
3. Moduł w serwisie materiałów — sprzeczny ze spec (rejestr jest wspólny); materiały skalowałyby się transferem wgrań.

Wgrywanie: **a) strumieniowo przez Admin BFF i rejestr** — wybrane (spec `:91`, rejestr pilnuje typu i rozmiaru, wgrywa
tylko redakcja). b) podpisany adres PUT — lżej dla serwisów, ale dochodzi potwierdzenie i sprzątanie niedokończonych wgrań;
można przejść później bez zmiany odczytu.

## Model

**`MediaFile`** (agregat): `Id` (GUID v7; kod pliku to ten GUID w base62, 22 znaki, reguła z `materials-domain.md:549`),
`Kind` (`image`, `audio`, `attachment`), `ContentType`, `SizeBytes`, `StorageKey`, `OriginalFileName`,
`CreatedAt`, `CreatedBy` (`sub` redaktora), `DeletedAt` (miękkie usunięcie, filtr zapytań jak w materiałach),
`RowVersion`.

**`MediaFileText`** (część agregatu, wiersz na plik i język): `Language`, `Alt`, `Caption`, `Transcript`,
`SubtitlesStorageKey` (opcjonalny plik WebVTT).

Reguły w domenie:
- `Kind` wynika z typu treści z listy dozwolonych (moja propozycja: obrazy `image/jpeg|png|webp|gif|svg+xml`,
  audio `audio/mpeg|mp4|aac|ogg|wav`, załączniki `application/pdf` i typy biurowe OOXML); inny typ → 422.
- Limity rozmiaru per rodzaj (propozycja: obraz 20 MB, załącznik 50 MB, audio 300 MB); przekroczenie → 413.
- Tekst alternatywny jest wymagany dla obrazu w każdym języku, dla którego plik ma teksty; długości pól jak dla pól
  materiału (alt 300, podpis 500, transkrypcja 100 000 znaków — propozycja). *(moja decyzja)* Publikacja nie sprawdza
  obecności tekstów w języku wersji (obraz w treści ma własny alt w markdownie, `materials-domain.md:519`); teksty da się
  usuwać także dla pliku w użyciu.
- Napisy tylko dla audio, typ `text/vtt`, limit 2 MB.
- Język to kod w formacie języka (ten sam value object co w materiałach, skopiowany); rejestr nie sprawdza słownika
  języków materiałów, bo serwisy się nie wołają.

Magazyn: ten sam SeaweedFS, osobny bucket rejestru. Klucz obiektu: `files/{kod}` i `subtitles/{kod}/{język}.vtt`.
Interfejs magazynu (`UploadAsync`, `GetTemporaryUrlAsync`, `DeleteAsync`) i adapter `S3MediaStorage` przechodzą z serwisu
materiałów razem z ich testami; z materiałów znikają adapter, sekcja `Storage` konfiguracji i check S3 w gotowości API i Workera.

Baza: własna baza rejestru na tym samym SQL Serverze, migracje EF w `Media.Infrastructure`.

## API rejestru

Uwierzytelnianie jak w materiałach (JWT, polityki per scope). Scope'y (propozycja): `media.read`, `media.write`,
`media.delete` dla redakcji, `media.access` dla BFF-ów czytelnika.

Redakcja:
- `POST /v1/media` — `multipart/form-data` z jednym plikiem; strumieniowo do magazynu; `201` z `Location` i
  `{ code, kind, contentType, sizeBytes }`.
- `GET /v1/media?kind=&cursor=&limit=` — lista do wyboru w panelu, od najnowszych, stronicowanie kursorem.
- `GET /v1/media/{code}` — plik z tekstami we wszystkich językach.
- `PUT /v1/media/{code}/texts/{language}` — `{ alt, caption, transcript }`; `DELETE` tego samego zasobu usuwa teksty języka.
- `PUT /v1/media/{code}/texts/{language}/subtitles` — ciało `text/vtt`; `DELETE` usuwa napisy.
- `POST /v1/media/lookup` — `{ codes }` → `{ found: [{ code, kind, contentType, sizeBytes }], missing: [code] }`;
  bez adresów; do sprawdzenia przed publikacją.
- `DELETE /v1/media/{code}` — miękkie usunięcie wiersza i usunięcie obiektów z magazynu; adresy przestają działać.

Czytelnik (wołane przez BFF w imieniu użytkownika):
- `POST /v1/media/resolve` — `{ codes, language, purpose: view|download }` →
  `{ items: [{ code, kind, contentType, sizeBytes, url, expiresAt, alt, caption, transcript, subtitlesUrl }], missing: [code] }`.
  Ważność adresu: `view` — obraz i załącznik 15 min, audio 4 h; `download` (paczka offline) — 4 h dla każdego
  rodzaju, żeby zdążyć pobrać całą paczkę (propozycja; spec: „minuty dla obrazów, dłużej dla długich nagrań”). `download`
  ustawia `Content-Disposition: attachment`. Teksty w żądanym języku; gdy ich brak — `null`. Plik usunięty → w `missing`.
- *(moja decyzja)* BFF-y wołają rejestr z tokenem użytkownika przekazanym dalej (`HeaderPropagation`, jak do materiałów);
  `CreatedBy` to `sub` redaktora, a `media.access` musi być w tokenie czytelnika (konfiguracja dostawcy tożsamości).

## Spięcie przez BFF-y

**Admin BFF**
- Przekazuje endpointy redakcyjne rejestru pod `/v1/media/...` (wgranie strumieniowo, `[RequestSizeLimit]` równy
  największemu limitowi rodzaju).
- Publikacja wersji materiału i kursu (`POST …/transitions` z `action: publish`): BFF pobiera wersję z serwisu materiałów
  (`mediaCodes` z treści), woła `lookup` w rejestrze; przy brakujących → 409 `missing_media` z listą kodów, bez wołania
  publikacji. Inne akcje przechodzą bez zmian. *(moja decyzja)* Redakcyjne szczegóły wersji kursu dostają `mediaCodes`, jak
  wersja materiału (dziś ma je tylko odczyt czytelnika) — zmiana w serwisie materiałów, OpenAPI i klientach.
- Zdjęcie osoby: *(moja decyzja)* sprawdzane przy zapisie osoby (Admin BFF woła `lookup` przed upsertem osoby z
  `photoMediaCode`), nie przy publikacji wersji.
- Usunięcie pliku: BFF pyta materiały `GET /v1/editorial/where-used` o kod pliku; gdy plik jest użyty → 409
  `media_in_use` z listą wersji; inaczej woła `DELETE` w rejestrze. *(moja decyzja)* `where-used` dla kodu pliku obejmuje też
  osoby, których zdjęciem jest ten plik (zmiana w serwisie materiałów). Usunięcie blokują wersje, które mogą jeszcze trafić
  do czytelnika: szkic, w recenzji, zatwierdzona, opublikowana (materiału i kursu) oraz osoby. Wersje wycofane i zastąpione
  nie blokują; ich treść traci wtedy plik, a odczyt zwraca go jako `missing`.
- *(moja decyzja)* Okno wyścigu między sprawdzeniem a akcją (lookup→publikacja, where-used→usunięcie) jest akceptowane:
  brak transakcji między serwisami; skutek to brakujący plik w opublikowanej wersji, który odczyt zwraca jako `missing`,
  a aplikacja pomija.

**Mental i Fizjo BFF** — adresy plików dostaje się osobną trasą: `GET /v1/contents/{contentId}/media` i
`GET /v1/courses/{courseId}/media`. BFF pobiera z serwisu materiałów odczyt materiału albo kursu (to sprawdza dostęp
czytelnika i daje `mediaCodes`, także zdjęcia autorów), woła `resolve` w rejestrze z `purpose: view` i językiem czytelnika
i zwraca `{ items, missing }` bez ETagu (`Cache-Control: no-store`). Szczegóły materiału i kursu z ETagiem zostają bez
zmian; aplikacja robi dwa wywołania na ekran. Paczka offline (`GET …/contents/{contentId}/offline`) dostaje adresy
`download` dla wszystkich kodów paczki.

## Zmiany poza rejestrem

- Serwis materiałów: usunięcie adaptera magazynu, konfiguracji `Storage`, checku S3 i ich testów (przeniesione do rejestru).
- `docs/spec/materials-domain.md`: odesłanie do rejestru tam, gdzie dziś opisuje go ogólnie; nowy dokument kontraktu
  `docs/contracts/bff-media.md`; aktualizacja `docs/contracts/bff-materials.md` (publikacja, paczka offline, nowe trasy).
- `docker-compose.yml`: bez nowych usług (SeaweedFS i SQL Server już są); konfiguracja deweloperska rejestru.

## Testy

Domena i aplikacja jak w materiałach; integracyjne na Testcontainers (SQL Server, SeaweedFS — fixture już istnieje);
testy BFF-ów na atrapie serwisów jak dziś; testy architektury dla `Media.*`; test dokumentu OpenAPI rejestru.

## Rozstrzygnięte pytania

1. Adresy plików dla czytelnika — osobna trasa w BFF czytelnika (wyżej), nie w szczegółach, bo ETag szczegółów i
   wygasające adresy się wykluczają. Adres nie trafia do odpowiedzi trzymanej w cache dłużej niż jego ważność.
2. Usunięcie pliku blokują wersje szkic, w recenzji, zatwierdzona, opublikowana oraz osoby; wycofane i zastąpione nie.

## Zostawione budującemu

Dokładne nazwy klas i tabel według konwencji, rozmieszczenie folderów wewnątrz projektów, kształt testów, wartości
konfiguracji deweloperskiej.
