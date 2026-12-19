# Magazyny plików i Vimeo: plan implementacji

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Serwis mediów trzyma pliki w S3, Azure Blob albo na DFS (wybór w konfiguracji), wideo w Vimeo, a audio w magazynie albo w Vimeo, zależnie od ustawienia.

**Architecture:** `IMediaStorage` dostaje trzy zamienne implementacje wybierane przez `Storage:Provider`. Vimeo stoi za osobnym portem `IVideoPlatform`; stan filmu jest częścią agregatu `MediaFile`, a posuwa go nowy host `Media.Worker`, który bierze zadania z bazy. Pliki z DFS płyną trasą aplikacja → BFF → media → DFS pod podpisanym adresem.

**Tech Stack:** .NET 10, MVC, EF Core/SQL Server, MediatR, AWSSDK.S3, Azure.Storage.Blobs 12.30.2, Microsoft.Extensions.Http.Resilience, ffmpeg, xUnit v3, Testcontainers (SeaweedFS, MsSql, Azurite 4.17.0).

**Spec:** `docs/superpowers/specs/2026-12-19-media-providers-design.md`

## Global Constraints

- Kontrolery z blokami, bez `=>`; płaskie strażniki, nazwane błędy w `MediaErrors`, `Result` jak w istniejących handlerach.
- Każdy BFF samodzielny: kod Mental i Fizjo jest powielony, bez wspólnej biblioteki. Serwisy się nie wołają.
- READ COMMITTED, bez Redis i bez RabbitMQ w mediach. Żadnych automatycznych migracji.
- Bez plików lokalnych: API, BFF i worker trzymają w pamięci najwyżej jeden bufor (8 MB).
- Nazwy kolumn z prefiksem `mfile_`. Domena używa tylko `System.*`; aplikacja nie zna EF, ASP.NET ani SDK magazynów.
- Sekrety (klucze, token, connection string) nie trafiają do `appsettings*.json` ani do logów; podpisane adresy też nie są logowane.
- Wartości domyślne konfiguracji dokładnie jak w sekcji „Konfiguracja” projektu; sekcje walidowane przy starcie.
- Commity bez wzmianek o AI. W trakcie tylko testy dotkniętych projektów; pełne `dotnet test` raz, w zadaniu 9.
- Po zmianie API: `UPDATE_OPENAPI=1 dotnet test --project tests/Media.IntegrationTests --filter-class Media.IntegrationTests.Http.OpenApiDocumentTests`, potem `dotnet refitter --settings-file src/Bff/{Mental,Fizjo,Admin}.Bff/Clients/Media/media.refitter`. Dalej: „odśwież klientów”.

## Review Focus

1. **SVG z DFS** jest wydawane z domeny BFF-a: skrypt w pliku nie może się wykonać (zadania 4 i 5).
2. **Odtwarzacz przerywa albo przewija**: żądanie z `Range` płynie bez buforowania, a zerwanie po stronie klienta nie daje błędu 5xx ani nie zostawia otwartego pliku (zadanie 5).
3. **Plik usunięty w trakcie konwersji**: worker nie zostawia filmu w Vimeo ani obiektu tymczasowego (zadanie 8).
4. **Worker ubity między utworzeniem filmu a końcem wysyłki**: ponowienie usuwa stary film i nie dubluje go (zadanie 8).
5. **Nietypowa nazwa pliku** (same emoji, `../../x`, 255 znaków, polskie znaki): klucz jest bezpieczny, a wgranie się udaje (zadanie 2).

---

### Task 1: Wybór magazynu i konfiguracja per magazyn

**Files:**
- Create: `src/Services/Media/Media.Infrastructure/Storage/StorageProvider.cs`, `.../Storage/IStorageProbe.cs`
- Rename: `S3StorageHealthCheck.cs` → `StorageHealthCheck.cs`; `S3StorageHealthCheckTests.cs` → `StorageHealthCheckTests.cs`
- Modify: `StorageModule.cs`, `S3StorageOptions.cs`, `S3MediaStorage.cs`, `Media.Api/Program.cs`, `Media.Api/appsettings.json`, `docker-compose.yml`
- Test: `tests/Media.IntegrationTests/Storage/StorageModuleTests.cs`, `Infrastructure/MediaAppFixture.cs`

**Interfaces:**
- Produces: `enum StorageProvider { S3, AzureBlob, Dfs }`; `interface IStorageProbe { Task ProbeAsync(CancellationToken ct); }`; `StorageHealthCheck(IStorageProbe probe)`, `Name = "storage"`; `S3StorageOptions.Section = "Storage:S3"`.

- [ ] **Step 1: Testy.** W `StorageModuleTests` klucze zmień na `Storage:S3:*`, dodaj `["Storage:Provider"] = "S3"` i testy:

```csharp
[Fact] public void Without_a_provider_the_default_is_S3()          // usuń Storage:Provider → BeOfType<S3MediaStorage>()
[Fact] public void An_unknown_provider_stops_the_registration()    // "Ftp" → AddStorage rzuca InvalidOperationException z "Storage:Provider"
```

- [ ] **Step 2:** `dotnet test --project tests/Media.IntegrationTests --filter-class Media.IntegrationTests.Storage.StorageModuleTests`. Expected: FAIL.
- [ ] **Step 3: Implementacja.** `AddStorage` czyta `Storage:Provider` (domyślnie `S3`) i w `switch` rejestruje opcje oraz implementację tylko tego magazynu jako `IMediaStorage` i `IStorageProbe` (ten sam singleton). `S3MediaStorage.ProbeAsync` staje się publiczną implementacją `IStorageProbe`. `AzureBlob` i `Dfs` do zadań 3 i 4 wpadają w gałąź nieznanego magazynu.
- [ ] **Step 4:** Compose: `Storage__Provider: S3`, `Storage__S3__*`; to samo w `MediaAppFixture` i `appsettings.json`.
- [ ] **Step 5:** `dotnet test --project tests/Media.IntegrationTests`. Expected: PASS.
- [ ] **Step 6:** Commit `refactor(media): the storage is chosen by Storage:Provider; S3 settings move to Storage:S3`.

---

### Task 2: Katalogi per materiał i kurs, czytelne nazwy

**Files:**
- Create: `src/Services/Media/Media.Domain/MediaFolder.cs`, `Media.Domain/MediaKey.cs`, migracja `LongerStorageKeys`
- Modify: `MediaFile.cs`, `MediaContentType.cs`, `UploadMedia.cs`, `Subtitles.cs`, `MediaFileConfiguration.cs`, `Media.Api/Controllers/MediaController.cs`, `src/Bff/Admin.Bff/Controllers/MediaController.cs`
- Test: `tests/Media.Domain.Tests/MediaKeyTests.cs`, `MediaFileTests.cs`, `MediaUseCaseTests.cs`, `MediaApiTests.cs`, `MediaOrchestrationTests.cs`

**Interfaces:**
- Produces:
  - `readonly record struct MediaFolder { string Value; static Result<MediaFolder> Create(Guid? contentId, Guid? courseId, DateTimeOffset now); }`
  - `static class MediaKey { const int MaxLength = 200; static string ForFile(MediaFolder folder, string? fileName, MediaContentType type, MediaCode code); static string Subtitles(string fileKey, LanguageCode language); static string Converted(string fileKey); }`
  - `MediaContentType.Extension` (`.png`, `.jpg`, `.webp`, `.gif`, `.svg`, `.mp3`, `.m4a`, `.aac`, `.ogg`, `.wav`, `.pdf`, `.docx`, `.xlsx`, `.pptx`)
  - `MediaFile.Upload(MediaCode code, string storageKey, MediaContentType type, long sizeBytes, string? originalFileName, string createdBy, DateTimeOffset now)`
  - `UploadMediaCommand(Stream Content, string? ContentType, string? FileName, Guid? ContentId = null, Guid? CourseId = null)`

- [ ] **Step 1: Testy domeny.** `C` to kod pliku, `M` to GUID materiału:

```csharp
[Theory]
[InlineData("Oddech 4-7-8.PNG", "image/png", "oddech-4-7-8-{C}.png")]
[InlineData("Zażółć gęślą jaźń.jpeg", "image/jpeg", "zazolc-gesla-jazn-{C}.jpg")]
[InlineData("../../etc/passwd", "application/pdf", "passwd-{C}.pdf")]
[InlineData("C:\\zdjecia\\sen.png", "image/png", "sen-{C}.png")]
[InlineData("😀😀.png", "image/png", "image-{C}.png")]
[InlineData(null, "audio/mpeg", "audio-{C}.mp3")]
public void A_key_is_readable_safe_and_unique(string? name, string type, string expected)   // pod materials/{M}/
[Fact] public void A_name_is_cut_to_60_characters()            // 255 × 'a' → część nazwy ma 60 znaków, cały klucz ≤ 200
[Fact] public void A_folder_comes_from_the_content_or_the_course_or_is_shared_by_month()
    // "materials/{M}", "courses/{K}", "shared/2026/12"
[Fact] public void A_content_and_a_course_together_are_invalid()   // validation_failed, pole "courseId"
[Fact] public void Subtitles_and_the_converted_file_lie_next_to_the_file()
    // "materials/M/sen-C.mp3" → "materials/M/sen-C.pl.vtt", "materials/M/sen-C.converted.mp4"; "files/C" → "files/C.pl.vtt"
```

- [ ] **Step 2:** `dotnet test --project tests/Media.Domain.Tests`. Expected: FAIL (kompilacja).
- [ ] **Step 3: Implementacja domeny.** Nazwa: część po ostatnim `/` lub `\`, bez rozszerzenia, `ł`→`l`, `Normalize(FormD)` bez znaków łączących, małe litery, każdy ciąg spoza `[a-z0-9]` na `-`, obcięte brzegowe `-`, do 60 znaków; pusta → rodzaj pliku. Usuń `FileKey` i `SubtitlesKey`. `SetSubtitles` zachowuje już zapisany klucz języka, dlatego dawne napisy zastępuje się na miejscu; handlery biorą klucz z `Texts`, a nie liczą go drugi raz.
- [ ] **Step 4:** `POST /v1/media` przyjmuje `[FromQuery] Guid? contentId, Guid? courseId`; niepoprawny folder odrzucany przed czytaniem strumienia. Admin BFF deklaruje te same parametry i dokleja je do ścieżki w `RelayBodyAsync`.
- [ ] **Step 5: Testy przypadków i HTTP.**

```csharp
An_upload_for_a_content_is_stored_under_its_folder                       // klucz zaczyna się od materials/{M}/
An_upload_with_a_content_and_a_course_is_422_and_stores_nothing
Subtitles_of_a_file_stored_before_the_folders_replace_the_old_object     // SubtitlesStorageKey "subtitles/{C}/pl.vtt" zostaje
An_upload_passes_the_content_and_the_course_to_the_registry              // Admin BFF: zapytanie contentId=… dochodzi
```

- [ ] **Step 6:** Kolumny `mfile_storage_key` i `mtext_subtitles_storage_key` na 200 znaków: `dotnet ef migrations add LongerStorageKeys --project src/Services/Media/Media.Infrastructure`. Migracja zawiera wyłącznie dwa `AlterColumn`.
- [ ] **Step 7:** Odśwież klientów; testy `Media.*` i `Admin.Bff.Tests`. Expected: PASS.
- [ ] **Step 8:** Commit `feat(media): files are grouped per material or course and carry readable names`.

---

### Task 3: Azure Blob Storage

**Files:**
- Create: `Media.Infrastructure/Storage/AzureBlobStorageOptions.cs`, `AzureBlobMediaStorage.cs`, `tests/Media.IntegrationTests/Storage/AzuriteFixture.cs`, `AzureBlobMediaStorageTests.cs`, `MediaStorageContract.cs`
- Modify: `StorageModule.cs`, `Directory.Packages.props`, csproj infrastruktury i testów, `S3MediaStorageTests.cs`, `tests/Media.ArchitectureTests/ArchitectureTests.cs`

**Interfaces:**
- Consumes: `IStorageProbe`, `StorageProvider`.
- Produces: `AzureBlobMediaStorage : IMediaStorage, IStorageProbe`; `AzureBlobStorageOptions { ConnectionString, Container, PublicEndpoint? }` w `Storage:AzureBlob`; `abstract class MediaStorageContract { protected abstract IMediaStorage Storage { get; } }` z testami wspólnymi dla S3 i Blob.

- [ ] **Step 1: Testy.** Przenieś z `S3MediaStorageTests` do `MediaStorageContract` testy odczytu, tylko-do-odczytu, wygaśnięcia, braku podpisu, `attachment`, `Range`, usunięcia brakującego klucza, adresu publicznego i zakresu ważności (0–7 dni). Dodaj wspólny `A_failed_read_leaves_no_object`: strumień rzuca po 9 MB, pobranie pod kluczem daje 404. W odmowach dopuść 401, 403 i 404, bo Azure odpowiada inaczej niż S3.
- [ ] **Step 2:** Filtr na `AzureBlobMediaStorageTests`. Expected: FAIL.
- [ ] **Step 3: Implementacja.** `BlobClient.UploadAsync` z `StorageTransferOptions { MaximumTransferSize = 8 MB, InitialTransferSize = 8 MB, MaximumConcurrency = 1 }` i typem treści. Adres: `GenerateSasUri` z samym odczytem i `BlobSasBuilder.ContentDisposition = "attachment"` dla `Download`; host podmieniany na `PublicEndpoint` (SAS nie podpisuje hosta). Usuwanie: `DeleteIfExistsAsync`. Sonda: `GetPropertiesAsync` kontenera. Connection string bez klucza konta zatrzymuje start błędem z nazwą `Storage:AzureBlob:ConnectionString`.
- [ ] **Step 4:** Test architektury: pola typów `Azure.*` tylko w `Media.Infrastructure.Storage`.
- [ ] **Step 5:** Testy `Media.IntegrationTests` i `Media.ArchitectureTests`. Expected: PASS.
- [ ] **Step 6:** Commit `feat(media): Azure Blob Storage as a storage provider`.

---

### Task 4: DFS w serwisie mediów

**Files:**
- Create: `Media.Infrastructure/Storage/DfsStorageOptions.cs`, `DfsMediaStorage.cs`, `DfsUrlSigner.cs`, `Media.Api/Controllers/MediaContentController.cs`
- Modify: `StorageModule.cs`
- Test: `tests/Media.IntegrationTests/Storage/DfsMediaStorageTests.cs`, `Http/MediaContentTests.cs`

**Interfaces:**
- Produces:
  - `DfsStorageOptions { string RootPath; string UrlSigningKey; }` w `Storage:Dfs`; klucz co najmniej 32 bajty.
  - `DfsMediaStorage : IMediaStorage, IStorageProbe` z `string? FindPath(string key)`: `null`, gdy pliku nie ma albo ścieżka wychodzi poza `RootPath`.
  - `DfsUrlSigner { string Sign(string key, UrlPurpose purpose, long expires); bool IsValid(string key, string? purpose, long expires, string? signature); }`
  - Adres **względny bez ukośnika na początku**: `v1/media/content/{key}?purpose=view&expires={unix}&signature={base64url}`. Z ukośnikiem .NET na Linuksie uznaje go za bezwzględny `file://`.

- [ ] **Step 1: Testy magazynu** (katalog tymczasowy):

```csharp
An_uploaded_file_is_under_its_key_and_no_temporary_file_is_left
A_failed_read_leaves_neither_the_file_nor_a_temporary_one
A_second_upload_replaces_the_file
Deleting_a_missing_key_does_not_throw
The_address_is_relative_without_a_leading_slash       // url.IsAbsoluteUri == false, OriginalString zaczyna się od "v1/media/content/"
A_key_outside_the_root_is_not_found                   // "../x", "/etc/passwd", "a/../../x"
A_missing_root_is_unhealthy
```

- [ ] **Step 2: Testy HTTP** (host z `Storage:Provider=Dfs`, bez tokenu użytkownika):

```csharp
A_signed_address_gives_the_whole_file_with_its_type              // 200, Content-Type z rozszerzenia, Accept-Ranges: bytes
A_range_gives_206_with_the_asked_bytes
A_range_past_the_end_is_416
Head_gives_the_length_without_a_body
A_changed_key_purpose_or_expiry_is_403                           // [Theory]
An_expired_address_is_403
A_download_address_is_an_attachment
An_svg_cannot_run_scripts                                        // CSP "sandbox; default-src 'none'; style-src 'unsafe-inline'; img-src data:", X-Content-Type-Options: nosniff
With_another_storage_the_route_is_404
```

- [ ] **Step 3:** Uruchom oba filtry. Expected: FAIL.
- [ ] **Step 4: Implementacja.** Zapis: `CreateDirectory`, plik `{klucz}.{guid}.tmp`, kopiowanie, `File.Move(overwrite: true)`; przy wyjątku usunięcie `.tmp`. Podpis: HMAC-SHA256 z `"{key}\n{purpose}\n{expires}"`, porównanie `CryptographicOperations.FixedTimeEquals`. Kontroler: `[AllowAnonymous]`, `[HttpGet("{**key}")]` i `[HttpHead("{**key}")]` na `v1/media/content`, odpowiedź `TypedResults.PhysicalFile(..., enableRangeProcessing: true)`; nagłówki CSP i `nosniff` dla każdego pliku, `Cache-Control: private, max-age` do końca ważności. Trasa jest w OpenAPI.
- [ ] **Step 5:** `dotnet test --project tests/Media.IntegrationTests`. Expected: PASS. Odśwież klientów; wzorce w plikach `.refitter` tej trasy nie obejmują, więc kod klientów się nie zmienia.
- [ ] **Step 6:** Commit `feat(media): a mounted DFS share as a storage provider, served under signed addresses`.

---

### Task 5: Pliki z DFS przez BFF-y czytelnika

**Files:** (dla Mental i Fizjo osobno)
- Create: `src/Bff/{Mental,Fizjo}.Bff/Controllers/MediaContentController.cs`, `MediaUrls.cs`
- Modify: `CatalogController.cs` (`ResolveAsync`), `Program.cs`, `appsettings.json`
- Test: `tests/Bff/Reader/MediaAddressTests.cs`, `tests/Bff/Reader/MediaContentTests.cs`

**Interfaces:**
- Consumes: adres względny z zadania 4.
- Produces: `PublicBaseUrl` (opcjonalny, główny klucz konfiguracji); `GET|HEAD /v1/media/content/{**key}`; klient `"MediaContent"` bez limitu czasu i bez handlera odporności.

- [ ] **Step 1: Testy.**

```csharp
A_relative_address_becomes_an_address_of_this_bff       // PublicBaseUrl "https://mental.test" → "https://mental.test/v1/media/content/…"; url i subtitlesUrl
Without_PublicBaseUrl_the_host_of_the_request_is_used
An_absolute_address_is_not_changed                      // http://s3.test/a
The_offline_package_has_absolute_addresses_too
The_content_goes_through_with_its_range                 // Range i If-Range dochodzą; 206, Content-Range, ETag, Content-Type, CSP i nosniff wracają
The_content_is_not_buffered                             // atrapa wysyła 1 bajt i wstrzymuje resztę: klient dostaje bajt przed końcem
A_client_that_leaves_cancels_the_call_to_the_registry   // token w atrapie anulowany, brak 5xx w logu
A_refusal_of_the_registry_passes_unchanged              // 403, 404, 416
The_content_needs_no_token
```

- [ ] **Step 2:** `dotnet test --project tests/Bff/Mental.Bff.Tests`. Expected: FAIL.
- [ ] **Step 3: Implementacja.** Kontroler przekazuje ścieżkę i zapytanie bez dekodowania, `ResponseHeadersRead`, kopiuje status i listę nagłówków: `Content-Type`, `Content-Length`, `Content-Range`, `Accept-Ranges`, `Content-Disposition`, `ETag`, `Last-Modified`, `Cache-Control`, `Content-Security-Policy`, `X-Content-Type-Options`; treść przez `CopyToAsync(Response.Body, HttpContext.RequestAborted)`.
- [ ] **Step 4:** Testy Mental i Fizjo. Expected: PASS.
- [ ] **Step 5:** Commit `feat(bff): files of the DFS storage reach the reader through the BFF`.

---

### Task 6: Stan Vimeo w domenie i adapter

**Files:**
- Create: `Media.Domain/VimeoAsset.cs`, `VimeoState.cs`; `Media.Application/Ports/IVideoPlatform.cs`, `Media.Application/MediaSettings.cs`; `Media.Infrastructure/Vimeo/{VimeoOptions,VimeoVideoPlatform,VimeoModule}.cs`; migracja `VimeoVideos`
- Modify: `MediaKind.cs` (`Video`), `MediaContentType.cs`, `MediaLimits.cs`, `MediaErrors.cs`, `MediaErrorCodes.cs`, `MediaKindNames.cs`, `MediaFile.cs`, `MediaFileConfiguration.cs`, `DependencyInjection.cs`, `appsettings.json`, `Media.Infrastructure.csproj` (`Microsoft.Extensions.Http.Resilience`)
- Test: `tests/Media.Domain.Tests/VimeoAssetTests.cs`, `tests/Media.IntegrationTests/Vimeo/VimeoVideoPlatformTests.cs`, `MediaFileRepositoryTests.cs`

**Interfaces:**
- Produces:

```csharp
public enum VimeoState { Pending, Uploading, Processing, Ready, Failed }
public sealed class VimeoAsset { string? VideoId; VimeoState State; int Attempts; DateTimeOffset? NextCheckAt; }
// MediaFile
public VimeoAsset? Vimeo { get; }
public bool IsReady { get; }                       // Vimeo is null albo Ready
public static Result<MediaFile> RegisterVideo(MediaCode code, string storageKey, MediaContentType type, long sizeBytes, long maxBytes,
    string? originalFileName, string createdBy, string videoId, DateTimeOffset now);      // Uploading
public void SendToVimeo(DateTimeOffset now);       // audio → Pending
public void VimeoUploadStarted(string videoId);    // zostaje Pending, pamięta VideoId
public void VimeoProcessing(DateTimeOffset nextCheckAt);
public void VimeoReady();  public void VimeoFailed();
public void RetryVimeoAt(DateTimeOffset nextCheckAt, bool countsAsAttempt);

public enum VideoStatus { Uploading, Processing, Ready, Failed, Missing }
public enum VideoLinkKind { Stream, SmallestFile, File }
public sealed record VideoUpload(string VideoId, Uri UploadUrl);
public sealed record VideoLink(Uri Url, string ContentType, long? SizeBytes, DateTimeOffset ExpiresAt);
public sealed class VideoPlatformBusyException(DateTimeOffset retryAt) : Exception { DateTimeOffset RetryAt; }
public interface IVideoPlatform
{
    bool Enabled { get; }
    Task<VideoUpload> CreateAsync(string title, long sizeBytes, CancellationToken ct);
    Task UploadAsync(Uri uploadUrl, Stream content, long sizeBytes, CancellationToken ct);
    Task<VideoStatus> GetStatusAsync(string videoId, CancellationToken ct);
    Task<VideoLink?> GetLinkAsync(string videoId, VideoLinkKind kind, CancellationToken ct);   // null = nie da się wydać
    Task DeleteAsync(string videoId, CancellationToken ct);                                    // brak filmu nie jest błędem
}
public enum AudioProvider { Storage, Vimeo }
public sealed record MediaSettings(AudioProvider AudioProvider, long MaxVideoBytes);
```

  `StorageKey` pozostaje wymagany także dla wideo: wyznacza katalog i nazwę napisów, a obiektu pod nim nie ma.

- [ ] **Step 1: Testy domeny:** przejścia stanów; `SetSubtitles` dozwolone dla audio i wideo, nadal nie dla obrazu; `RegisterVideo` ponad `maxBytes` → `media_too_large`; `MediaContentType.Create` zna `video/mp4` (`.mp4`), `video/quicktime` (`.mov`), `video/webm` (`.webm`), ale `UploadMediaCommand` z wideo → `unsupported_media_type` i nic nie zapisuje.
- [ ] **Step 2: Testy adaptera** na atrapie `HttpMessageHandler`:

```csharp
Create_declares_the_size_the_tus_approach_and_the_privacy    // POST me/videos: upload.approach=tus, upload.size, privacy.view=nobody, privacy.embed=private, name; nagłówek Accept application/vnd.vimeo.*+json;version=3.4
Upload_continues_from_the_offset_the_server_confirms         // PATCH z Upload-Offset 0, odpowiedź częściowa → kolejny PATCH od potwierdzonego miejsca w tym samym strumieniu
Upload_does_not_send_the_token_to_the_upload_address
Status_maps_the_answer                                       // [Theory] upload.status + transcode.status → VideoStatus; 404 → Missing
Stream_link_is_hls_with_its_expiry                           // application/vnd.apple.mpegurl, SizeBytes null
A_file_link_is_the_best_not_above_DownloadMaxHeight          // min(width,height) ≤ 720; gdy wszystkie większe, najmniejszy
The_smallest_file_link_is_the_lowest_rendition
A_link_is_reused_for_the_configured_part_of_its_life         // 2 wywołania w połowie czasu → 1 zapytanie; po połowie → 2
After_429_no_call_is_made_until_the_reset                    // X-RateLimit-Reset; GetLinkAsync → null, GetStatusAsync → VideoPlatformBusyException; linki z pamięci działają
A_link_of_an_unreachable_platform_is_null
Without_a_token_it_is_disabled
Vimeo_audio_without_a_token_stops_the_start                  // OptionsValidationException z "Vimeo:AccessToken"
```

- [ ] **Step 3:** Uruchom oba projekty. Expected: FAIL.
- [ ] **Step 4: Implementacja.** `HttpClient` z `BaseAddress` i `AddStandardResilienceHandler` (`DisableForUnsafeHttpMethods`, 429 bez ponawiania). Wysyłka na `uploadUrl` osobnym klientem bez tokenu i bez limitu czasu. Zapytania z filtrem pól (`fields=`), bo podwaja to limit. Pamięć adresów: `IMemoryCache`, klucz film + rodzaj. `Vimeo:LinkCacheFraction` w zakresie 0–1.
- [ ] **Step 5:** Mapowanie: `OwnsOne` w tej samej tabeli, kolumny `mfile_vimeo_id` (50), `mfile_vimeo_state` (16), `mfile_vimeo_attempts`, `mfile_vimeo_next_check_at`, wszystkie opcjonalne; `'video'` w `CK_mfile_mfile_kind`; indeks filtrowany na `mfile_vimeo_next_check_at`. Migracja `VimeoVideos`. Test repozytorium: plik z Vimeo i bez niego wracają z bazy bez zmian.
- [ ] **Step 6:** Testy `Media.*`. Expected: PASS.
- [ ] **Step 7:** Commit `feat(media): the state of a Vimeo video on a file and the Vimeo client`.

---

### Task 7: Wideo: wgranie, odczyt, usunięcie, publikacja

**Files:**
- Create: `Media.Application/Features/RegisterVideo.cs`
- Modify: `MediaSummary.cs`, `ListMedia.cs`, `GetMedia.cs`, `ResolveMedia.cs`, `DeleteMedia.cs`, `MediaRequests.cs`, `Media.Api/Controllers/MediaController.cs`; Admin BFF: `MediaController.cs`, `MediaChecks.cs`, `VersionsController.cs`, `CourseVersionsController.cs`, `media.refitter` (`"^/v1/media/videos$"`)
- Test: `tests/Media.Application.Tests/VideoUseCaseTests.cs`, `Fakes/FakeVideoPlatform.cs`, `MediaApiTests.cs`, `MediaOrchestrationTests.cs`

**Interfaces:**
- Consumes: wszystko z zadania 6.
- Produces: `RegisterVideoCommand(string? FileName, string? ContentType, long SizeBytes, Guid? ContentId, Guid? CourseId) : IRequest<Result<RegisteredVideo>>`; `RegisteredVideo(string Code, Uri UploadUrl)`; `Status` (`ready|pending|uploading|processing|failed`) w `MediaSummary`, `MediaListItem`, `MediaDetail`; `ResolvedMedia.SizeBytes` typu `long?`; `MediaChecks.CheckAsync(codes, ct)` → `MediaCheck(IReadOnlyList<string> Missing, IReadOnlyList<string> NotReady)`.

- [ ] **Step 1: Testy przypadków użycia.**

```csharp
A_registered_video_gets_an_upload_address_and_waits_for_the_file     // 201, status uploading
A_video_without_vimeo_is_refused_as_video_not_supported
A_video_over_the_limit_creates_nothing_in_vimeo
A_row_that_is_not_saved_removes_the_video
Resolve_gives_a_ready_video_as_hls_with_the_expiry_of_the_platform   // i subtitlesUrl z magazynu
Resolve_for_download_gives_a_file_link                               // wideo → File, audio w Vimeo → SmallestFile
Resolve_puts_a_video_that_is_not_ready_or_has_no_link_in_missing     // pozostałe pliki wracają normalnie
Deleting_a_video_removes_it_from_vimeo
Lookup_gives_the_status
```

- [ ] **Step 2: Testy Admin BFF.**

```csharp
Publishing_a_version_with_a_file_that_is_not_ready_is_409_media_not_ready   // codes; publikacja nie jest wołana; materiał i kurs
A_missing_file_is_reported_before_one_that_is_not_ready                     // missing_media
A_video_is_registered_through_the_bff                                       // 201 z uploadUrl
```

- [ ] **Step 3:** Uruchom oba projekty. Expected: FAIL.
- [ ] **Step 4: Implementacja.** `POST /v1/media/videos` (`media.write`, 201, `Location: /v1/media/{code}`). `resolve` o miejscu pliku decyduje po `file.Vimeo`, nigdy po ustawieniu. Usunięcie: wiersz, potem obiekty magazynu (plik, `MediaKey.Converted`, napisy), potem film, gdy jest `VideoId`.
- [ ] **Step 5:** Odśwież klientów; testy `Media.*` i trzech BFF-ów. Expected: PASS.
- [ ] **Step 6:** Commit `feat(media): videos live in Vimeo; a file that is not ready blocks the publication`.

---

### Task 8: Media.Worker i audio w Vimeo

**Files:**
- Create: `src/Services/Media/Media.Worker/{Media.Worker.csproj,Program.cs,VimeoBackgroundService.cs,NoCurrentUser.cs,appsettings.json,Dockerfile}`; `Media.Application/Features/ProcessVimeoFile.cs`, `Media.Application/Ports/IAudioConverter.cs`; `Media.Infrastructure/Conversion/{FfmpegOptions,FfmpegAudioConverter}.cs`
- Modify: `IMediaStorage` i trzy implementacje, `IMediaFileRepository`, `UploadMedia.cs`, `Materials.sln`, `docker-compose.yml` (`media-worker`)
- Test: `tests/Media.Application.Tests/ProcessVimeoFileTests.cs`, `tests/Media.IntegrationTests/{Persistence/ClaimTests.cs,Conversion/FfmpegAudioConverterTests.cs}`

**Interfaces:**
- Consumes: `IVideoPlatform`, metody Vimeo na `MediaFile`, `MediaKey.Converted`, `MediaSettings`.
- Produces:

```csharp
// IMediaStorage
Task<StoredObject> OpenReadAsync(string key, CancellationToken ct);                          // StoredObject(Stream Content, long SizeBytes) : IAsyncDisposable
Task<string> GetConverterInputAsync(string key, TimeSpan validFor, CancellationToken ct);    // S3/Blob: adres podpisany na wewnętrzny endpoint, DFS: ścieżka pliku
// IMediaFileRepository
Task<MediaFile?> ClaimForVimeoAsync(DateTimeOffset now, TimeSpan lease, CancellationToken ct);
public interface IAudioConverter { Task ConvertToMp4Async(string input, Func<Stream, CancellationToken, Task> store, CancellationToken ct); }
public sealed class AudioConversionException(string message) : Exception(message);
public sealed record ProcessVimeoFileCommand : IRequest<bool>;                               // false = nie było zadania
public sealed record WorkerSettings(TimeSpan StatusCheckInterval, TimeSpan RetryDelay, int MaxAttempts, TimeSpan ConversionTimeout, TimeSpan AbandonedUploadAfter);
```

- [ ] **Step 1: Testy przetwarzania** (atrapy portów, `FakeClock`):

```csharp
Audio_uploaded_in_the_vimeo_mode_waits_for_conversion_and_is_not_ready      // AudioProvider.Vimeo → Pending; obraz bez zmian
Audio_in_the_storage_mode_never_touches_vimeo
Pending_audio_is_converted_sent_and_becomes_processing                      // obiekt .converted.mp4 usunięty, oryginał zostaje
When_vimeo_is_ready_the_original_is_removed_and_the_file_is_ready           // najpierw usunięcie, potem zapis
A_failed_conversion_is_retried_later_and_later_and_then_fails               // 1, 2, 4, 8 min; po 5. próbie Failed, oryginał zostaje, .converted.mp4 i film usunięte
A_repeated_attempt_removes_the_video_of_the_previous_one                    // VideoId zapisane przed wysyłką
A_file_deleted_during_the_conversion_leaves_no_video_and_no_converted_object
A_busy_platform_waits_until_its_reset_without_losing_an_attempt
An_unreachable_platform_never_fails_a_file_that_is_processing               // tylko ponowny termin
An_abandoned_video_upload_is_removed_after_the_configured_time              // film i wiersz
After_the_mode_changes_to_storage_the_vimeo_files_still_resolve_from_vimeo
```

- [ ] **Step 2: Testy na SQL Serverze i ffmpeg.** `Two_workers_never_claim_the_same_file` (20 plików, 4 równoległe pętle, każdy kod dokładnie raz), `A_claim_that_was_not_finished_returns_after_its_lease`. Konwerter w kontenerze zbudowanym z obrazu workera: MP3, M4A z `moov` na końcu i WAV → MP4 ze ścieżkami `h264` i `aac` o długości ±0,5 s (`ffprobe`); uszkodzony plik → `AudioConversionException`, a anulowanie kończy proces.
- [ ] **Step 3:** Uruchom oba projekty. Expected: FAIL.
- [ ] **Step 4: Przejęcie zadania.** Odczyt najstarszego wiersza z `NextCheckAt <= now`, potem `ExecuteUpdateAsync` z warunkiem na odczytaną wartość `NextCheckAt`, ustawiający `now + lease`; 0 zmienionych wierszy → następny kandydat. `lease = ConversionTimeout + 1 min`, a całe zadanie ma limit `ConversionTimeout`.
- [ ] **Step 5: ffmpeg.** `ProcessStartInfo.ArgumentList`, bez powłoki; stderr czytane równolegle (ostatnie 4 KB do błędu, z wyciętym adresem wejścia), niezerowy kod wyjścia → wyjątek także wtedy, gdy zapis się udał:

```
-nostdin -v error -i {input} -f lavfi -i color=c=black:s={VideoSize}:r={FrameRate}
-map 1:v -map 0:a:0 -shortest -c:v libx264 -tune stillimage -pix_fmt yuv420p -c:a aac -b:a {AudioBitrate}
-movflags frag_keyframe+empty_moov+default_base_moof -f mp4 pipe:1
```

- [ ] **Step 6: Host.** Jak `Materials.Worker`: `/health`, `/healthz`. `VimeoBackgroundService` w pętli wysyła komendę w nowym scope, czeka `Worker:PollInterval` po `false`; wyjątek loguje i idzie dalej. Bez tokenu Vimeo pętla nie startuje, jest jeden wpis w logu. Obraz: `aspnet:10.0-noble` z `apt-get install -y --no-install-recommends ffmpeg`, użytkownik `$APP_UID`.
- [ ] **Step 7:** Testy `Media.*`; `docker build -f src/Services/Media/Media.Worker/Dockerfile -t media-worker .`. Expected: PASS i zbudowany obraz.
- [ ] **Step 8:** Commit `feat(media): a worker turns audio into Vimeo videos when Audio:Provider is Vimeo`.

---

### Task 9: Dokumenty, stos lokalny, pełny regres

**Files:** `docs/contracts/bff-media.md`, `docs/spec/materials-domain.md`, `README.md`, `docker-compose.yml`

- [ ] **Step 1:** Kontrakt: parametry `contentId`/`courseId`, `POST /v1/media/videos`, `status`, kody `video_not_supported` i `media_not_ready`, `sizeBytes` bywa `null`, trasa `content`, tabela „co dostaje czytelnik”. Usuń zdania, że wideo nie jest przyjmowane.
- [ ] **Step 2:** Spec: wyjątek DFS od pobierania wprost z magazynu oraz Vimeo. README: tabela konfiguracji (`Storage:*`, `Audio`, `Vimeo`, `Worker`, `Ffmpeg`, `PublicBaseUrl`), `Media.Worker`, zmiana kluczy `Storage:*` → `Storage:S3:*`, dwie nowe migracje do ręcznego zastosowania, montowanie udziału w k8s (zapis dla `$APP_UID`, ten sam `UrlSigningKey` we wszystkich podach), wymagania konta Vimeo.
- [ ] **Step 3:** Migracje na lokalnej bazie i `docker compose up -d --build`. Sprawdź: wgranie obrazu dla materiału (klucz w SeaweedFS), potem to samo z `Storage__Provider=Dfs` na wolumenie: adres z Mental BFF zwraca plik i 206 dla `Range`. Przywróć S3.
- [ ] **Step 4:** Pełne `dotnet build` (0 ostrzeżeń) i `dotnet test`. Expected: PASS.
- [ ] **Step 5:** Commit `docs: storage providers and Vimeo in the contract, the spec and the README`.
- [ ] **Step 6: Próba na koncie Vimeo**, gdy jest token: trzy punkty z projektu („Do sprawdzenia na prawdziwym koncie Vimeo”). Bez tokenu zgłoś je jako niesprawdzone.
