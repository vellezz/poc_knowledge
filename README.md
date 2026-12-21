# Materiały

Serwis domenowy materiałów (baza wiedzy aplikacji zdrowotnej) i trzy BFF-y przed nim. Serwis odpowiada za katalog treści
(materiały i kursy, wersje, obieg redakcyjny, słowniki, wyszukiwanie w Meilisearch), bibliotekę użytkownika (ulubione,
postęp, ukończenia, oceny, zapisy na kursy) i zdarzenia integracyjne (outbox i inbox MassTransit na RabbitMQ). Pliki
trzyma osobny rejestr mediów (`src/Services/Media`): pliki w S3, Azure Blob albo na DFS,
wideo w Vimeo, teksty per język i tymczasowe adresy.
Serwisy wołają wyłącznie BFF-y i nie wołają się nawzajem; aplikacja mobilna i panel redakcyjny rozmawiają z BFF-ami.

Stos: .NET 10, EF Core + SQL Server, MediatR, MassTransit 8.5 + RabbitMQ, Meilisearch, SeaweedFS (S3), ffmpeg,
Refit/Refitter w BFF-ach, xUnit v3. Układ projektów i reguły kodu pochodzą ze wzorca organizacji (czysta architektura,
jeden projekt na BFF); zasady i decyzje: `docs/superpowers/plans/2026-12-02-template-alignment.md`.

## Układ repozytorium

```
src/
  Services/Materials/
    Materials.Domain/          agregaty, obiekty wartości, zdarzenia domenowe, interfejsy repozytoriów (tylko BCL)
    Materials.Contracts/       zdarzenia integracyjne (rekordy, bez zależności)
    Materials.Application/     Features/{Agregat}/{PrzypadekUżycia}/, translatory zdarzeń, potok
    Materials.Infrastructure/  Persistence (zapis i odczyt), Features (zapytania; ta sama ścieżka co zapytanie w Application), Search, Messaging, Migrations
    Materials.Api/             Controllers/{Editorial,Reader,ClientEvents,Library}, Requests, Responses, ExceptionHandlers,
                               Filters, Http (wspólna obsługa HTTP), Program.cs, openapi/Materials.Api.json
    Materials.Worker/          konsumenci MassTransit i dostarczanie outboxa
  Services/Media/
    Media.Domain/  Media.Application/  Media.Infrastructure/ (Persistence, Storage, Vimeo, Conversion, Migrations)
    Media.Api/                 kontrolery, Program.cs, openapi/Media.Api.json
    Media.Worker/              pliki w drodze do Vimeo: konwersja audio (ffmpeg), stan filmów
  Bff/
    Mental.Bff/  Fizjo.Bff/  Admin.Bff/   samodzielne: kontrolery, Clients/{Materials,Media} (Refitter), Program.cs
  Web/
    materials-editorial/   panel redakcyjny (Angular) pokazywany w iframe aplikacji głównej; osobny README
tests/
  Materials.Domain.Tests/  Materials.Application.Tests/  Materials.IntegrationTests/  Materials.ArchitectureTests/
  Media.Domain.Tests/  Media.Application.Tests/  Media.IntegrationTests/  Media.ArchitectureTests/
  Bff/Mental.Bff.Tests/  Bff/Fizjo.Bff.Tests/  Bff/Admin.Bff.Tests/  (wspólne pliki: Bff/Shared, Bff/Reader)
docs/
  contracts/   events.md (zdarzenia, kolejki, zdrowie), bff-materials.md (granica BFF i serwisu, zakresy, kody błędów),
               bff-media.md (rejestr mediów, trasy plików w BFF-ach, sprawdzenia przed publikacją i usunięciem)
  spec/        materials-domain.md (specyfikacja domeny)
  superpowers/plans/   plany (historia; aktualny: 2026-12-02-template-alignment.md)
```

Zależności między projektami pilnują testy architektury (`tests/Materials.ArchitectureTests`, `BoundaryTests` w testach BFF-ów).

## Docker

Całe rozwiązanie w kontenerach (infrastruktura, oba serwisy z ich Workerami i trzy BFF-y). Migracji nic nie stosuje
automatycznie: przy pierwszym uruchomieniu i po każdej nowej migracji stosuje się je ręcznie, zanim ruszą serwisy:

```
docker compose up -d mssql rabbitmq meilisearch seaweedfs seaweedfs-init
dotnet ef database update --project src/Services/Materials/Materials.Infrastructure --connection "Server=127.0.0.1,1433;Database=materials;User Id=sa;Password=Materials_Dev_1!;TrustServerCertificate=True"
dotnet ef database update --project src/Services/Media/Media.Infrastructure --connection "Server=127.0.0.1,1433;Database=media;User Id=sa;Password=Materials_Dev_1!;TrustServerCertificate=True"
docker compose up -d --build
curl "http://localhost:18112/dev/token?sub=redaktor-1"         # token redakcji z Admin BFF
curl "http://localhost:18110/dev/token?sub=czytelnik-1"        # token czytelnika z Mental BFF
```

| Host | Adres na komputerze |
|---|---|
| `Materials.Api` | `http://localhost:18100` |
| `Media.Api` | `http://localhost:18101` |
| `Mental.Bff`, `Fizjo.Bff`, `Admin.Bff` | `http://localhost:18110`, `18111`, `18112` |
| panel redakcyjny w testowej aplikacji głównej | `http://localhost:18121` |
| sam panel (poza ramką bierze token testowy) | `http://localhost:18120` |

- Każdy host ma `Dockerfile` w swoim katalogu (budowany z katalogu głównego repozytorium, np.
  `docker build -f src/Bff/Admin.Bff/Dockerfile -t admin-bff .`). Obraz uruchomieniowy to chiseled `aspnet:10.0-noble-chiseled-extra`
  (bez powłoki, użytkownik nie-root, port 8080), jak we wzorcu organizacji. Wyjątkiem jest `Media.Worker`: ma ffmpeg z pakietów
  dystrybucji, więc stoi na `aspnet:10.0-noble` (też nie-root).
- Serwisy same nie migrują baz i nie ma kontenera z migracjami; w każdym środowisku migracje stosuje się ręcznie
  (`dotnet ef database update` albo skrypt SQL z `dotnet ef migrations script --idempotent`).
- Kubełek `media` zakłada jednorazowy kontener `seaweedfs-init`.
- Uwierzytelnianie: środowisko `Development` z kluczem testowym (`Auth:SigningKey`) i wystawcą `http://dev-auth.local`
  zamiast CIAM; token wystawia BFF (sekcja „Token bez CIAM”), a `tools/dev-token.cs` robi to samo z linii poleceń
  (wszyscy odbiorcy i zakresy).
- Adresy tymczasowe plików wskazują `http://localhost:8333` (`Storage__S3__PublicEndpoint`), więc pobiera się je z komputera.
- Żaden host nie zapisuje plików lokalnie: wgranie idzie strumieniem z Admin BFF przez rejestr do magazynu
  (`docs/contracts/bff-media.md`).
- Vimeo jest lokalnie wyłączone. Włącza je zmienna `VIMEO_ACCESS_TOKEN` przy `docker compose up`, a audio w Vimeo dodatkowo
  `AUDIO_PROVIDER=Vimeo`.

## Token bez CIAM (lokalnie i na środowisku testowym)

Dopóki nie ma CIAM, hosty sprawdzają tokeny podpisane kluczem testowym (`Auth:SigningKey`, HS256), a każdy BFF wystawia je
sam: `GET /dev/token` (bez uwierzytelnienia; w OpenAPI BFF-a i w Scalarze) zwraca `{ accessToken, expiresAt }`, ważny 8 h.

- Parametry (w Scalarze do wyboru z list): `userType` (typ użytkownika z `DevToken:UserTypes` BFF-a, wyznacza zakresy;
  Admin: `author`, `reviewer`, `publisher`, `admin`; Mental i Fizjo: `reader`), `sub` (domyślnie `test-user`), `scope`
  (kilka zakresów zamiast zakresów typu), `claim` (dodatkowe claimy `nazwa=wartość`, np. `name=Anna`, kilka naraz).
  Nowy typ użytkownika dodaje się w `appsettings.json` BFF-a, bez zmiany kodu.
- Odbiorcy: ten BFF (`Auth:Audiences`) i serwisy za nim (`DevToken:Audiences`: `materials-api`, `media-api`), więc token
  działa w BFF-ie i bezpośrednio w serwisach, ale nie w innym BFF-ie.
- Endpoint istnieje tylko z kluczem testowym (bez niego 404), a klucz host przyjmuje wyłącznie w środowisku `Development`
  albo `Testing`; na produkcji host z kluczem nie wstanie.

Środowisko testowe k8s: wystarczy `ASPNETCORE_ENVIRONMENT=Testing`. Każdy host ma `appsettings.Testing.json` z tym samym
wystawcą (`http://test-auth.local`, bez CIAM nie jest wołany), tym samym kluczem testowym, swoim odbiorcą, a BFF-y także
z adresami serwisów (`http://materials-api:8080`, `http://media-api:8080` — nazwy usług w klastrze). Klucz jest w
repozytorium świadomie: chroni tylko środowisko testowe, a host z kluczem nie wstanie poza `Development` i `Testing`.

Przejście na CIAM to tylko konfiguracja: usunąć `Auth__SigningKey`, ustawić `Auth__Authority` na adres CIAM i środowisko
inne niż `Testing`; `/dev/token` przestaje wtedy istnieć.

## Uruchomienie lokalne

Wymagane: .NET SDK z `global.json`, Docker. Narzędzia lokalne (`dotnet-ef`, `refitter`): `dotnet tool restore`.

```
docker compose up -d mssql rabbitmq meilisearch seaweedfs seaweedfs-init   # sama infrastruktura (S3 na 8333)
dotnet tool restore
dotnet ef database update --project src/Services/Materials/Materials.Infrastructure --connection "<ConnectionStrings:Materials>"
dotnet run --project src/Services/Materials/Materials.Api
dotnet run --project src/Services/Materials/Materials.Worker
dotnet ef database update --project src/Services/Media/Media.Infrastructure --connection "<ConnectionStrings:Media>"
dotnet run --project src/Services/Media/Media.Api
dotnet run --project src/Services/Media/Media.Worker      # tylko z Vimeo; ffmpeg w PATH albo Ffmpeg__Path
dotnet run --project src/Bff/Mental.Bff      # i/lub Fizjo.Bff, Admin.Bff
```

Serwis nie migruje bazy przy starcie. Compose jest tylko do pracy lokalnej (domyślne hasła, SeaweedFS bez ograniczeń dostępu).
Domyślne dane z compose: SQL Server `sa` / `Materials_Dev_1!` na `127.0.0.1,1433` (porty compose słuchają tylko na tym komputerze; z nazwą `localhost` klient SQL próbuje najpierw IPv6 i nie łączy się), RabbitMQ `materials` / `materials-dev`, klucz główny
Meilisearch `materials-dev-master-key`. Rejestr mediów używa tego samego SQL Servera (własna baza, schemat `media`) i
SeaweedFS z compose; kubełek `media` zakłada `seaweedfs-init` (rejestr go nie zakłada). SeaweedFS z compose nie sprawdza
kluczy, ale rejestr ich wymaga: lokalnie dowolne, np. `Storage__S3__AccessKey=dev`, `Storage__S3__SecretKey=dev`.

## Konfiguracja hostów

Sekrety (hasła, klucze) tylko ze zmiennych środowiskowych albo magazynu sekretów (`Sekcja__Klucz`), nigdy z plików w repozytorium.

| Klucz | Api | Worker | Znaczenie |
|---|---|---|---|
| `ConnectionStrings:Materials` | tak | tak | baza (schemat `materials`: dane, outbox, inbox) |
| `ConnectionStrings:RabbitMq` | tak | tak | `amqp://użytkownik:hasło@host:port/vhost` (`amqps://` dla TLS); brak wartości zatrzymuje start magistrali |
| `Meilisearch:Url`, `ApiKey`, `IndexPrefix`, `TaskTimeout`, `RequestTimeout` | tak | tak | wyszukiwanie (domyślne w `appsettings.json`); indeks na język to `IndexPrefix` + kod języka, domyślnie `materials_pl` (materiały i kursy); Worker indeksuje |
| `ClientEventCleanup:KeepFor`, `Interval`, `BatchSize` | nie | tak | Worker usuwa identyfikatory zdarzeń z telefonów starsze niż `KeepFor` (90 dni), co `Interval` (1 dzień), po `BatchSize` (5000) naraz; po tym czasie to samo zdarzenie wysłane ponownie policzyłoby się drugi raz |
| `BinCleanup:KeepFor`, `Interval`, `BatchSize` | nie | tak | Worker usuwa na stałe materiały i kursy, które leżą w koszu panelu dłużej niż `KeepFor` (30 dni), co `Interval` (1 dzień), po `BatchSize` (100) kursów i tyle samo materiałów w jednej rundzie. Znikają razem ze wszystkimi wersjami i nie da się ich już przywrócić. Materiał, który wciąż jest lekcją jakiegoś kursu (także kursu w koszu), zostaje do czasu, aż ten kurs zniknie albo przestanie go używać. Postępy, oceny i zapisy czytelników nie są usuwane |
| `ScheduledPublication:Interval`, `BatchSize` | nie | tak | Worker co `Interval` (1 minuta) publikuje sprawdzone wersje, których zaplanowany termin minął, najwyżej `BatchSize` (50) materiałów i tyle samo kursów naraz. Wersja pojawia się więc najwyżej o `Interval` po terminie |
| `EditorialSearch:Engine`, `SyncInterval`, `BatchSize`, `MaxHits`, `PruneInterval` | tak | tak | Czym panel szuka tekstu na listach materiałów i kursów. `Meilisearch`: osobny indeks `{IndexPrefix}editorial` ze wszystkimi wersjami, także szkicami; worker dosyła zmienione wersje co `SyncInterval` (5 s) po `BatchSize` (200), a po starcie wysyła wszystkie od nowa; jedno zapytanie zwraca najwyżej `MaxHits` (1000) wersji; po starcie i potem co `PruneInterval` (1 godzina) worker usuwa z indeksu wersje, których już nie ma w bazie. `FullText`: indeks pełnotekstowy SQL Servera, tworzony migracją `EditorialFullTextIndex` tylko na serwerze, który ma tę funkcję (lokalnie obraz `docker/mssql-fts`); po doinstalowaniu funkcji później trzeba wykonać ręcznie polecenia z `Migrations/FullTextIndex.cs`, a dopóki indeksu nie ma, szukanie tekstu odpowiada 503 `search_unavailable` (powód jest w logu). `Scan` (domyślnie): baza czyta każdą wersję, bez żadnych wymagań. Każdy silnik znajduje słowo wpisane bez polskich znaków. Oba indeksy szukają słów: każde musi wystąpić; niedokończone może być każde (`FullText`) albo tylko ostatnie (`Meilisearch`, który za to wybacza literówki) i nadążają za zapisem z opóźnieniem do kilku sekund; `Scan` szuka dokładnie wpisanego ciągu od razu |
| `Auth:Authority`, `Auth:Audiences` | tak | nie | walidacja JWT użytkownika (metadane OIDC); `Audiences` to odbiorcy serwisu |
| `Auth:SigningKey` | tylko testy i praca lokalna | nie | klucz symetryczny HS256; poza środowiskami `Development` i `Testing` serwis z nim nie wystartuje |

Rejestr mediów (`Media.Api` i `Media.Worker`). `Storage`, `Audio` i `Vimeo` muszą być w obu takie same:

| Klucz | Api | Worker | Znaczenie |
|---|---|---|---|
| `ConnectionStrings:Media` | tak | tak | baza rejestru (schemat `media`) |
| `Auth:Authority`, `Auth:Audiences`, `Auth:SigningKey` | tak | nie | jak w serwisie materiałów; `Audiences` to odbiorcy rejestru |
| `Storage:Provider` | tak | tak | `S3` (domyślnie), `AzureBlob` albo `Dfs`; jeden na wdrożenie, sprawdzana jest tylko jego sekcja |
| `Storage:S3:ServiceUrl`, `Bucket`, `AccessKey`, `SecretKey` | tak | tak | wymagane dla `S3`; zły albo brakujący adres zatrzymuje start |
| `Storage:S3:PublicEndpoint` | tak | nie | adres S3 widoczny dla aplikacji (podpis adresów tymczasowych); pusty = `ServiceUrl` |
| `Storage:AzureBlob:ConnectionString`, `Container` | tak | tak | wymagane dla `AzureBlob`; connection string z kluczem konta, bo nim podpisuje się adresy SAS |
| `Storage:AzureBlob:PublicEndpoint` | tak | nie | adres Blob widoczny dla aplikacji, gdy jest inny niż w connection stringu |
| `Storage:Dfs:RootPath`, `UrlSigningKey` | tak | tak | wymagane dla `Dfs`: katalog, pod którym zamontowano udział, i klucz podpisu adresów (co najmniej 32 bajty) |
| `Audio:Provider` | tak | tak | `Storage` (domyślnie): audio w magazynie; `Vimeo`: worker robi z audio film i wysyła go do Vimeo |
| `Vimeo:AccessToken` | tak | tak | token konta; bez niego wideo jest wyłączone, a `Audio:Provider=Vimeo` zatrzymuje start |
| `Vimeo:PrivacyView`, `PrivacyEmbed` | tak | tak | prywatność nowych filmów (`nobody`, `private`) |
| `Vimeo:MaxVideoBytes`, `DownloadMaxHeight` | tak | nie | limit wideo (5 GB); największa wersja w paczce offline (720) |
| `Vimeo:LinkCacheFraction` | tak | nie | przez jaką część ważności adres z Vimeo jest wydawany ponownie (0,5); oszczędza limit zapytań |
| `Vimeo:Resilience` | tak | tak | opcjonalnie: limity czasu, ponowienia, wyłącznik |
| `Vimeo:AbandonedUploadAfter` | nie | tak | po jakim czasie znika wideo, którego plik nie dotarł (doba) |
| `Worker:PollInterval`, `StatusCheckInterval`, `RetryDelay`, `MaxAttempts`, `ConversionTimeout` | nie | tak | rytm pracy (10 s, 30 s), ponowienia konwersji (od 1 min, dwa razy dłużej za każdym razem, 5 prób), limit jednej (30 min) |
| `Ffmpeg:Path`, `VideoSize`, `FrameRate`, `AudioBitrate` | nie | tak | program i parametry filmu z audio |

BFF-y (`Mental.Bff`, `Fizjo.Bff`, `Admin.Bff`):

| Klucz | Znaczenie |
|---|---|
| `Auth:Authority` | wystawca tokenów (wymagany) |
| `Auth:Audiences` | odbiorca BFF-a: `mental-bff`, `fizjo-bff` albo `admin-bff` |
| `Downstream:Materials:BaseAddress` | bezwzględny adres http/https serwisu (wymagany) |
| `Downstream:Materials:Resilience` | opcjonalnie: limity czasu, ponowienia, wyłącznik |
| `Downstream:Media:BaseAddress` | bezwzględny adres http/https rejestru mediów (wymagany) |
| `Downstream:Media:Resilience` | opcjonalnie, jak dla serwisu materiałów |
| `Cors:AllowedOrigins` | tylko Admin: domeny panelu redakcyjnego (lista); pusta = żadna przeglądarka z innej domeny |
| `PublicBaseUrl` | publiczny adres BFF-a w adresach plików z DFS; pusty = adres żądania (za proxy ustawić) |

Host z brakującą albo złą wartością nie wstaje. BFF przekazuje token użytkownika bez zmian, więc ten sam token musi mieć w `aud`
odbiorców BFF-a, serwisu materiałów i rejestru mediów (wartości z ich `Auth:Audiences`). Szczegóły:
`docs/contracts/bff-materials.md`, `docs/contracts/bff-media.md`.

Środowisko `Testing` (testy, praca lokalna bez CIAM): `Auth:SigningKey` zastępuje metadane OIDC kluczem symetrycznym.

## Testy

```
dotnet build Materials.sln                        # 0 ostrzeżeń (TreatWarningsAsErrors)
dotnet test tests/Materials.ArchitectureTests
dotnet test tests/Materials.Domain.Tests
dotnet test tests/Materials.Application.Tests
dotnet test tests/Materials.IntegrationTests      # Docker: Testcontainers (SQL Server, RabbitMQ, Meilisearch)
dotnet test tests/Media.Domain.Tests              # analogicznie Media.Application.Tests, Media.ArchitectureTests
dotnet test tests/Media.IntegrationTests          # Docker: Testcontainers (SQL Server, SeaweedFS, Azurite) i obraz z ffmpeg
dotnet test tests/Bff/Mental.Bff.Tests            # analogicznie Fizjo.Bff.Tests, Admin.Bff.Tests (bez Dockera)
```

Do `dotnet test` nie przekazywać `--nologo` (platforma testowa xUnit v3 go odrzuca).

## OpenAPI i klienci BFF-ów

OpenAPI serwisu (`src/Services/Materials/Materials.Api/openapi/Materials.Api.json`) jest zatwierdzone w repozytorium; z niego
Refitter generuje klientów BFF-ów. Test `OpenApiDocumentTests` generuje dokument z hosta testowego i porównuje go z plikiem
(końce linii bez znaczenia); ze zmienną `UPDATE_OPENAPI=1` najpierw nadpisuje plik. Po zmianie API (PowerShell; w bashu
`UPDATE_OPENAPI=1 dotnet test …`):

```
$env:UPDATE_OPENAPI=1; dotnet test --project tests/Materials.IntegrationTests --filter-class Materials.IntegrationTests.Http.OpenApiDocumentTests
dotnet refitter --settings-file src/Bff/Mental.Bff/Clients/Materials/materials.refitter     # to samo dla Fizjo.Bff i Admin.Bff
```

Rejestr mediów tak samo: `src/Services/Media/Media.Api/openapi/Media.Api.json`, test
`Media.IntegrationTests.Http.OpenApiDocumentTests`, klienci `src/Bff/{Projekt}/Clients/Media/media.refitter` (Admin bierze
trasy redakcji, Mental i Fizjo tylko `resolve`). `GeneratedClientTests` sprawdza każdy plik `.refitter` BFF-a.

Test serwisu potrzebuje Dockera (host testów integracyjnych).

Dokument OpenAPI (`/openapi/v1.json` w serwisie, `/openapi/public.json` w BFF-ach) i Scalar (`/scalar`) są wystawiane
tylko przy `OpenApi:Enabled=true`, bez tokenu. Domyślnie (`appsettings.json`) są wyłączone; włącza je
`appsettings.Testing.json` i lokalny `docker-compose.yml` (`OpenApi__Enabled`).

Zatwierdzić zmienione pliki; różnica jest częścią przeglądu zmiany kontraktu.

## Uwagi wdrożeniowe

- **Zmienione klucze konfiguracji.** Zniknęły `Events:Transport` i `RabbitMq:*`; w Api i Workerze wymagane jest
  `ConnectionStrings__RabbitMq`. Manifesty wdrożeniowe trzeba zaktualizować.
- **Procesy.** Api tylko zapisuje zdarzenia do outboxa (w transakcji zmiany); na brokera wysyła je i konsumuje `Materials.Worker`.
  Bez Workera wiadomości czekają w bazie. Szczegóły i topologia kolejek: `docs/contracts/events.md`.
- **Awaria Meilisearch.** Wyszukiwanie zwraca 503 `search_unavailable`, a zapisy w Api działają. Po powrocie silnika:
  wywołać `POST /v1/editorial/search/reindex` (zakres `materials.search.reindex`) i opróżnić
  `materials-content-published_error` oraz `materials-content-withdrawn_error`.
- **Zdrowie.** Sondy opisuje sekcja „Sondy Kubernetes” niżej. Adresy zmieniły się na `/health` (liveness) i `/healthz`
  (readiness); `/health/live`, `/health/ready`, `/health/startup` i raport monitoringu zniknęły, sondy startup nie ma —
  zaktualizować manifesty i monitoring.
- **Migracja `Initial` została wygenerowana na nowo** (jeden kontekst, jeden schemat `materials`). Wolno ją stosować tylko na
  świeżej bazie, przed pierwszym wdrożeniem; istniejących baz sprzed wyrównania nie da się nią uaktualnić.
- **Izolacja.** Domyślny READ COMMITTED, bez RCSI. Współbieżność optymistyczna (`rowversion`) i unikalne indeksy mapowane na
  konflikty; ofiara zakleszczenia to 503 `retry_later` (`Retry-After: 1`).
- **Rejestr mediów.** Nowy host `Media.Api` z własną bazą (migracja `Initial`) i magazynem; serwis materiałów nie ma już
  sekcji `Storage` ani sondy S3. BFF-y wymagają `Downstream__Media__BaseAddress`, a tokeny — odbiorcy rejestru i zakresów
  `media.*` (`docs/contracts/bff-media.md`).
- **Magazyny mediów i Vimeo.**
  - Klucze `Storage:*` przeszły do `Storage:S3:*` (np. `Storage__Bucket` → `Storage__S3__Bucket`); ze starymi rejestr nie wstanie.
  - Przed nową wersją zastosować ręcznie migracje rejestru `LongerStorageKeys` i `VimeoVideos`.
  - Nowy host `Media.Worker` jest potrzebny tylko z Vimeo. Może mieć kilka podów: pliki dzielą między siebie przez bazę.
  - Zmiana `Storage:Provider` nie przenosi plików; trzeba je skopiować pod tymi samymi kluczami przed przełączeniem.
  - Po powrocie `Audio:Provider` do `Storage` token Vimeo i worker muszą zostać, dopóki są tam pliki.
  - Konto Vimeo: plan Standard lub wyższy, token z zakresami `public`, `private`, `upload`, `edit`, `delete`, `video_files`.
  - Każdy film ma w opisie `materials-media: {kod}`; po tym poznaje się na koncie, do którego pliku należy. Opisu nie zmieniać.
- **DFS w Kubernetes.** Udział montuje się (np. sterownikiem CSI SMB) w `Storage:Dfs:RootPath` w podach `Media.Api` i `Media.Worker`,
  z prawem zapisu dla użytkownika obrazu (`$APP_UID`, 1654; przy CIFS opcje `uid`, `gid`). `UrlSigningKey` musi być ten sam we
  wszystkich podach. `/healthz` sprawdza, czy katalog istnieje i daje się wylistować;
  pustego katalogu bez zamontowanego udziału nie rozpozna.
- **Magazyn plików.** Kubełek (w Azure kontener) zakłada wdrożenie (np. Job Kubernetes albo hook Helm przed instalacją), nigdy rejestr. Obraz
  SeaweedFS jest przypięty (`chrislusf/seaweedfs:4.53`); compose nie włącza uwierzytelniania S3, więc nadaje się tylko lokalnie.
- **Odporność.** Wyłącznie mechanizmy bibliotek: komenda przegrywająca wyścig współbieżności — potok Polly v8
  (`AddResiliencePipeline`, 3 próby); Meilisearch — `AddResilienceHandler` (limity czasu, ponowienia odczytów, wyłącznik);
  konsumenci — `UseMessageRetry` MassTransit; S3 — ponowienia SDK AWS (tryb `Standard`); BFF-y —
  `AddStandardResilienceHandler`, ponowienia tylko bezpiecznych odczytów (GET, HEAD, OPTIONS), wyłącznik nie liczy
  odpowiedzi 503 serwisu.

## Sondy Kubernetes

Te same adresy w każdym hoście, zarejestrowane i zmapowane wprost w `Program.cs`; bez tokenu, poza OpenAPI. Liveness nie
sprawdza zależności, więc awaria bazy czy brokera nie restartuje podów. Co wchodzi w gotowość i dlaczego:
`docs/contracts/events.md` („Zdrowie”).

| Host | `livenessProbe` | `readinessProbe` |
|---|---|---|
| Api | `/health` | `/healthz`: SQL Server, magazyn (gdy skonfigurowany) |
| Worker | `/health` | `/healthz`: SQL Server, RabbitMQ, magazyn (gdy skonfigurowany) |
| `Media.Api`, `Media.Worker` | `/health` | `/healthz`: SQL Server, wybrany magazyn (bez Vimeo) |
| BFF-y | `/health` | `/healthz`: bez zależności (serwis obsługuje wyłącznik) |

Api i Worker (port kontenera `8080`):

```yaml
livenessProbe:
  httpGet: { path: /health, port: 8080 }
  periodSeconds: 10
  timeoutSeconds: 2
  failureThreshold: 3
readinessProbe:
  httpGet: { path: /healthz, port: 8080 }
  periodSeconds: 10
  timeoutSeconds: 5
  failureThreshold: 3
```

BFF-y (`Mental.Bff`, `Fizjo.Bff`, `Admin.Bff`):

```yaml
livenessProbe:
  httpGet: { path: /health, port: 8080 }
  periodSeconds: 10
  timeoutSeconds: 2
  failureThreshold: 3
readinessProbe:
  httpGet: { path: /healthz, port: 8080 }
  periodSeconds: 5
  timeoutSeconds: 2
  failureThreshold: 3
```
