# Rejestr mediów — plan wdrożenia

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Serwis rejestru mediów (wgrywanie, teksty per język, napisy, podpisane adresy) spięty przez BFF-y z materiałami.

**Architecture:** Nowy serwis `src/Services/Media` w układzie materiałów (Domain/Application/Infrastructure/Api), własna
baza na tym samym SQL Serverze i własny bucket w SeaweedFS. Serwisy się nie wołają: Admin BFF sprawdza pliki przed
publikacją i użycie przed usunięciem, BFF-y czytelnika zamieniają kody plików na adresy osobną trasą.

**Tech Stack:** .NET 10, ASP.NET Core MVC, EF Core (SQL Server), MediatR, AWSSDK.S3, Refit/Refitter, xUnit v3,
Testcontainers (MsSql, SeaweedFS).

**Spec:** `docs/superpowers/specs/2026-12-07-media-registry-design.md` (wiążący); kontekst:
`docs/spec/materials-domain.md:60-133, :549`. Zależy od zakończonej zmiany
`docs/superpowers/specs/2026-12-07-content-id-instead-of-slug-design.md` (trasy czytelnika po id).

## Global Constraints

- Układ, konwencje i wzorce kopiowane z `src/Services/Materials` i `tests/Materials.*`; zero wspólnej biblioteki między
  serwisami i BFF-ami (kod wspólny — np. base62, `LanguageCode`, `Result` — kopiowany).
- Kontrolery: akcje zawsze z blokiem `{ return …; }`, nigdy `=>`.
- Płaskie strażniki `if (…) return XErrors.Y;`, nazwane błędy, `Result`, value objecty zamiast gołych stringów.
- SQL Server READ COMMITTED (bez RCSI), bez Redisa. Nazwy w bazie według konwencji materiałów (prefiks tabeli w
  kolumnach) pilnowanej testem jak `tests/Materials.IntegrationTests/NamingConventionTests.cs`.
- ProblemDetails: `AddProblemDetails()` bez dopisywania kodu do błędów frameworka; błędy przypadków użycia mają `code`.
- Health: `/health` (liveness, bez checków), `/healthz` (baza + magazyn).
- Kod pliku: GUID v7 w base62, 22 znaki (`materials-domain.md:549`; formater jak `Materials.Domain.Markup.ExternalId`).
- Typy dozwolone: obraz `image/jpeg|png|webp|gif|svg+xml`, audio
  `audio/mpeg|mp4|aac|ogg|wav`, załącznik `application/pdf` i OOXML
  (`application/vnd.openxmlformats-officedocument.wordprocessingml.document|spreadsheetml.sheet|presentationml.presentation`);
  inny → 422 `unsupported_media_type`.
- Limity: obraz 20 MB, załącznik 50 MB, audio 300 MB → 413 `media_too_large`; napisy `text/vtt` do 2 MB,
  tylko dla audio. Wideo jeszcze nie (`video/*` → 422 `unsupported_media_type`); docelowo przez dostawcę typu Vimeo.
- Teksty: alt ≤ 300, podpis ≤ 500, transkrypcja ≤ 100 000 znaków; alt wymagany dla obrazu.
- Ważność adresów: `view` — obraz i załącznik 15 min, audio 4 h; `download` — 4 h, `Content-Disposition: attachment`.
- Scope'y: `media.read`, `media.write`, `media.delete` (redakcja), `media.access` (czytelnik).
- Klucze obiektów: `files/{kod}`, `subtitles/{kod}/{język}.vtt`.
- Commity po angielsku w stylu historii, bez wzmianek o AI i bez `Co-Authored-By`.
- Testy obszaru po każdym zadaniu; pełny `dotnet test Materials.sln` raz, w zadaniu 8.

## Review Focus

1. Wgranie 300 MB audio przez Admin BFF: nie może go uciąć 30-sekundowy całkowity limit standardowej odporności ani
   domyślny limit treści Kestrela (30 MB) — wymaga osobnego klienta do wgrań i `RequestSizeLimit` (zadania 4, 6).
2. `resolve` dla kodu usuniętego, nieistniejącego albo w złym formacie: trafia do `missing`, nie 4xx/5xx całego żądania
   (zadanie 2, test).
3. Usunięcie pliku użytego tylko przez wycofaną albo zastąpioną wersję przechodzi; użytego przez szkic → 409
   `media_in_use` (zadania 5, 6, testy).
4. Typ treści deklarowany przez klienta z parametrem (`image/png; charset=…`) albo wielkimi literami — normalizacja przed
   porównaniem z listą (zadanie 1, test).
5. Odczyt adresów przez BFF czytelnika dla materiału bez plików: 200 z pustymi listami, bez wołania rejestru (zadanie 7).

---

### Task 1: Domena rejestru

**Files:**
- Create: `src/Services/Media/Media.Domain/` (csproj, `MediaCode`, `MediaKind`, `MediaContentType`, `LanguageCode`,
  `MediaFile`, `MediaFileText`, `MediaErrors`, `MediaErrorCodes`, `Result`/`Failure` skopiowane z materiałów)
- Create: `tests/Media.Domain.Tests/`
- Modify: `Materials.sln`

**Interfaces — Produces:**
- `MediaCode.New() : MediaCode`, `MediaCode.TryParse(string?, out MediaCode)`, `MediaCode.Value : string`, `MediaCode.Id : Guid`
- `MediaContentType.Create(string?) : Result<MediaContentType>` (normalizuje: bez parametrów, małe litery), `.Kind : MediaKind`
- `MediaFile.Upload(MediaCode code, MediaContentType type, long sizeBytes, string originalFileName, string createdBy, DateTimeOffset now) : Result<MediaFile>`
- `MediaFile.SetTexts(LanguageCode, string? alt, string? caption, string? transcript) : Result`, `RemoveTexts(LanguageCode) : Result`
- `MediaFile.SetSubtitles(LanguageCode, long sizeBytes) : Result` (ustawia `SubtitlesStorageKey`), `RemoveSubtitles(LanguageCode) : Result`
- `MediaFile.Delete(DateTimeOffset now)`; właściwości `StorageKey` (`files/{kod}`), `Texts`, `DeletedAt`

- [ ] Testy: kod ma 22 znaki i wraca z `TryParse`; zły kod nie przechodzi; `image/PNG; x=y` → `image/png`, `Kind=image`;
  `text/html` → `unsupported_media_type`; obraz 20 MB + 1 bajt → `media_too_large`, audio 300 MB przechodzi; `video/mp4` → `unsupported_media_type`; alt pusty dla
  obrazu → `validation_failed`; alt 301 znaków → błąd; napisy dla obrazu → błąd; napisy 2 MB + 1 → `media_too_large`;
  `RemoveTexts` usuwa też napisy języka.
- [ ] Implementacja według testów; uruchom `dotnet test tests/Media.Domain.Tests` — PASS.
- [ ] Commit `feat(media): the domain of the media registry`.

### Task 2: Aplikacja rejestru

**Files:**
- Create: `src/Services/Media/Media.Application/` (MediatR + pipeline jak w materiałach; `MediaScopes`; porty
  `IMediaFileRepository`, `IMediaStorage` z `UploadAsync`, `GetTemporaryUrlAsync(key, validFor, UrlPurpose, ct)`,
  `DeleteAsync`; `ICurrentUser`; `TimeProvider`)
- Create: `tests/Media.Application.Tests/` (fałszywki portów jak `tests/Materials.Application.Tests/Fakes`)

**Interfaces — Produces (komendy/zapytania i DTO):**
- `UploadMediaCommand(Stream Content, string ContentType, long SizeBytes, string FileName) → MediaSummary(Code, Kind, ContentType, SizeBytes)`
- `ListMediaQuery(string? Kind, string? Cursor, int Limit) → page jak listy materiałów (kursor)`
- `GetMediaQuery(string Code) → MediaDetail(…, Texts: [{Language, Alt, Caption, Transcript, HasSubtitles}])`
- `PutMediaTextsCommand(Code, Language, Alt, Caption, Transcript)`, `DeleteMediaTextsCommand(Code, Language)`
- `PutSubtitlesCommand(Code, Language, Stream, long SizeBytes)`, `DeleteSubtitlesCommand(Code, Language)`
- `LookupMediaQuery(IReadOnlyList<string> Codes) → { Found: MediaSummary[], Missing: string[] }`
- `DeleteMediaCommand(Code)` — miękkie usunięcie + usunięcie obiektów (plik i napisy)
- `ResolveMediaQuery(Codes, Language, Purpose) → { Items: [{Code, Kind, ContentType, SizeBytes, Url, ExpiresAt, Alt, Caption, Transcript, SubtitlesUrl}], Missing }`

- [ ] Testy: upload zapisuje obiekt pod `files/{kod}` przed zapisem wiersza, a błąd zapisu wiersza usuwa obiekt;
  `resolve` z kodem złym, nieistniejącym i usuniętym → wszystkie w `missing`; ważności z Global Constraints
  (obraz `view` 15 min, audio `view` 4 h, obraz `download` 4 h); teksty w innym języku → `null`;
  `lookup` dzieli na `found`/`missing`; usunięcie usuwa obiekty pliku i napisów; brak pliku → 404 `media_not_found`.
- [ ] Implementacja; `dotnet test tests/Media.Application.Tests` — PASS.
- [ ] Commit `feat(media): the use cases of the media registry`.

### Task 3: Infrastruktura rejestru

**Files:**
- Create: `src/Services/Media/Media.Infrastructure/` (`MediaDbContext`, konfiguracje, filtr `DeletedAt`, `RowVersion`,
  migracja `Initial`, repozytorium, `DependencyInjection.AddInfrastructure`)
- Move (git mv + zmiana przestrzeni nazw): `src/Services/Materials/Materials.Infrastructure/Storage/*` →
  `src/Services/Media/Media.Infrastructure/Storage/` (bez `IMediaStorage`/`UrlPurpose`, które są w Application)
- Move: `tests/Materials.IntegrationTests/Storage/*` → `tests/Media.IntegrationTests/Storage/`
- Modify: `src/Services/Materials/Materials.Infrastructure/DependencyInjection.cs`, `Materials.Api/Program.cs`,
  `Materials.Worker/Program.cs`, `appsettings*.json` materiałów — usunięcie `AddStorage`, sekcji `Storage`, checku S3
- Create: `tests/Media.IntegrationTests/` (fixture SQL Server + SeaweedFS na wzór `MaterialsAppFixture`, `TestHost` skopiowany),
  test konwencji nazw

- [ ] Testy integracyjne: repozytorium zapisuje i czyta plik z tekstami; usunięty plik niewidoczny; test konwencji nazw;
  przeniesione testy magazynu przechodzą.
- [ ] `dotnet test tests/Media.IntegrationTests` i `dotnet build Materials.sln` — PASS; testy obszaru magazynu w
  materiałach usunięte, `dotnet test tests/Materials.IntegrationTests --filter FullyQualifiedName~Health` — PASS.
- [ ] Commit `feat(media): persistence and storage of the media registry; storage leaves the materials service`.

### Task 4: API rejestru

**Files:**
- Create: `src/Services/Media/Media.Api/` (Program na wzór `Materials.Api/Program.cs`: JWT, polityki scope'ów,
  `AddProblemDetails`, health, OpenAPI `v1` z OperationId `{Controller}_{Action}`, Scalar; kontrolery `MediaController`,
  `MediaTextsController`, `MediaResolveController`; `openapi/Media.Api.json` generowany jak w materiałach)
- Create: `tests/Media.ArchitectureTests/` (jak `tests/Materials.ArchitectureTests`: zależności warstw, styl API, aktualność
  dokumentu OpenAPI)
- Modify: `docker-compose.yml` / konfiguracja deweloperska (baza `media`, bucket rejestru)

Trasy i statusy dokładnie według sekcji „API rejestru” spec. `POST /v1/media` przyjmuje `IFormFile` z
`[RequestSizeLimit(300 MB)]` i `[RequestFormLimits(MultipartBodyLengthLimit = 300 MB)]`; `PUT …/subtitles` czyta treść
`text/vtt` z ciała.

- [ ] Testy HTTP (integracyjne): 201 z `Location` i kodem; 422 i 413 z `code`; 401/403 bez scope'u; `resolve` zwraca
  adres, który daje się pobrać z SeaweedFS (`HttpClient.GetAsync` → 200 i te same bajty); `download` ma
  `Content-Disposition: attachment`; `DELETE` → adres przestaje działać; `/healthz` zdrowe.
- [ ] `dotnet test tests/Media.IntegrationTests tests/Media.ArchitectureTests` — PASS.
- [ ] Commit `feat(media): the HTTP API of the media registry`.

### Task 5: Zmiany w serwisie materiałów

**Files:**
- Modify: `Materials.Application/Features/CourseVersions/GetCourseVersion/*` — redakcyjne szczegóły wersji kursu dostają
  `mediaCodes` (jak `VersionDetail`)
- Modify: zapytanie `where-used` (Application + Infrastructure) — dla kodu pliku: wersje materiałów i kursów w stanach
  szkic, w recenzji, zatwierdzona, opublikowana oraz osoby z `PhotoMediaCode`; element listy dostaje rodzaj `person` z
  kodem i językiem osoby
- Modify: `Materials.Api/openapi/Materials.Api.json`, klienci Refitter w trzech BFF-ach, `docs/contracts/bff-materials.md`

**Interfaces — Produces:** pole `mediaCodes: string[]` w szczegółach wersji kursu; element `where-used`
`{ kind: content|course|person, contentId?, courseId?, versionId?, personCode?, language, … }` (zachowaj istniejące pola).

- [ ] Testy integracyjne: wersja kursu z `media:` w treści zwraca kod w `mediaCodes`; `where-used` dla kodu pliku zwraca
  szkic i osobę, a nie zwraca wycofanej i zastąpionej wersji.
- [ ] `dotnet test tests/Materials.IntegrationTests --filter "FullyQualifiedName~WhereUsed|FullyQualifiedName~CourseVersion"` — PASS.
- [ ] Commit `feat(catalog): course version media codes; where-used of a media file lists live versions and persons`.

### Task 6: Admin BFF

**Files:**
- Create: `src/Bff/Admin.Bff/Clients/Media/` (`media.refitter` z `Media.Api.json`, wygenerowany `IMediaApi`),
  `MediaServiceOptions` (`Downstream:Media`), `Controllers/MediaController.cs`
- Modify: `Admin.Bff/Program.cs` (klient `Media` z `AddStandardResilienceHandler` i `AddHeaderPropagation`; osobny
  nazwany klient `MediaUpload` bez całkowitego limitu czasu standardowej odporności, użyty tylko do wgrania),
  `Controllers/VersionsController.cs` i `CourseVersionsController.cs` (publikacja), `PersonsController.cs` (upsert)
- Create/Modify: `tests/Bff/Admin.Bff.Tests/Http/*` (atrapa drugiego serwisu na wzór `StubDownstream`)

Zachowanie według sekcji „Spięcie przez BFF-y → Admin BFF” spec: przekazanie tras redakcyjnych; `publish` → pobranie
wersji, `lookup` jej `mediaCodes`, braki → 409 `missing_media` z `codes`; upsert osoby z `photoMediaCode` → `lookup`,
brak → 422 `missing_media`; `DELETE /v1/media/{code}` → `where-used`, użyty → 409 `media_in_use` z listą, inaczej
`DELETE` w rejestrze. Problemy rejestru przekazywane jak problemy materiałów (`DownstreamExceptionFilter`).

- [ ] Testy: publikacja z brakującym plikiem → 409 i brak wywołania przejścia w materiałach; publikacja bez braków →
  przejście wołane; inna akcja niż `publish` nie woła rejestru; usunięcie użytego pliku → 409 bez wywołania `DELETE`;
  wgranie przekazuje plik i typ treści do rejestru; niedostępny rejestr → 503.
- [ ] `dotnet test tests/Bff/Admin.Bff.Tests` — PASS.
- [ ] Commit `feat(admin-bff): media relay, media checks before publishing and before deleting a file`.

### Task 7: Mental i Fizjo BFF

**Files:**
- Create w każdym: `Clients/Media/` (Refitter), `MediaServiceOptions`
- Modify w każdym: `Program.cs`, `Controllers/CatalogController.cs`
- Create/Modify: `tests/Bff/Reader/*`, `tests/Bff/{Mental,Fizjo}.Bff.Tests`

Trasy `GET /v1/contents/{contentId}/media` i `GET /v1/courses/{courseId}/media`: odczyt z materiałów (ten sam co
szczegóły, z experience BFF-a), kody = `mediaCodes` + `photoMediaCode` autorów (bez duplikatów), `resolve` z
`purpose: view` i językiem odczytanej wersji; odpowiedź `{ items, missing }`, `Cache-Control: no-store`, bez ETagu.
Pusta lista kodów → `{ items: [], missing: [] }` bez wołania rejestru. Paczka offline: odpowiedź materiałów plus pole
`media` (`resolve` z `purpose: download` dla wszystkich kodów paczki), `Cache-Control: no-store`, bez ETagu.

- [ ] Testy (wspólne w `tests/Bff/Reader` dla obu BFF-ów): trasa zwraca adresy z rejestru dla kodów z materiału i
  zdjęć autorów; materiał bez plików nie woła rejestru; 404 z materiałów przechodzi bez wołania rejestru; paczka offline
  woła `resolve` z `download`; nagłówek `no-store`.
- [ ] `dotnet test tests/Bff/Mental.Bff.Tests tests/Bff/Fizjo.Bff.Tests` — PASS.
- [ ] Commit `feat(reader-bff): media addresses of a content and a course; download addresses in the offline package`.

### Task 8: Dokumenty i pełny regres

**Files:**
- Create: `docs/contracts/bff-media.md` (trasy Admin BFF i czytelnika dotyczące plików, kody błędów)
- Modify: `docs/contracts/bff-materials.md`, `docs/spec/materials-domain.md` (odesłanie do rejestru), `README.md`
  (nowy serwis, uruchamianie)

- [ ] Uzupełnij dokumenty.
- [ ] Pełny `dotnet test Materials.sln` — wszystko PASS (podaj liczby).
- [ ] Commit `docs(media): contracts and README of the media registry`.
