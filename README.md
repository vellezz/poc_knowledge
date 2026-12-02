# Materiały

Serwis domenowy materiałów (baza wiedzy aplikacji zdrowotnej) i trzy BFF-y przed nim. Serwis odpowiada za katalog treści
(materiały i kursy, wersje, obieg redakcyjny, słowniki, wyszukiwanie w Meilisearch), bibliotekę użytkownika (ulubione,
postęp, ukończenia, oceny, zapisy na kursy), zdarzenia integracyjne (outbox i inbox MassTransit na RabbitMQ) oraz magazyn
plików na SeaweedFS (adresy tymczasowe S3). Wołają go wyłącznie BFF-y; aplikacja mobilna i panel redakcyjny rozmawiają z BFF-ami.

Stos: .NET 10, EF Core + SQL Server, MediatR + FluentValidation, MassTransit 8.5 + RabbitMQ, Meilisearch, SeaweedFS (S3),
Refit/Refitter w BFF-ach, xUnit v3. Układ projektów i reguły kodu pochodzą ze wzorca organizacji (czysta architektura,
jeden projekt na BFF); zasady i decyzje: `docs/superpowers/plans/2026-12-02-template-alignment.md`.

## Układ repozytorium

```
src/
  Services/Materials/
    Materials.Domain/          agregaty, obiekty wartości, zdarzenia domenowe, interfejsy repozytoriów (tylko BCL)
    Materials.Contracts/       zdarzenia integracyjne (rekordy, bez zależności)
    Materials.Application/     Features/{Agregat}/{PrzypadekUżycia}/, walidatory, translatory zdarzeń, potok
    Materials.Infrastructure/  Persistence (zapis i odczyt), Features (zapytania), Search, Messaging, Storage, Migrations
    Materials.Api/             kontrolery MVC, żądania, Program.cs, openapi/Materials.Api.json
    Materials.Worker/          konsumenci MassTransit i dostarczanie outboxa
  Bff/
    Mental.Bff/  Fizjo.Bff/  Admin.Bff/   kontrolery, Clients/Materials (Refitter), Program.cs
    Bff.Common/                wspólny kod techniczny BFF-ów (bez kontrolerów i bez wywołań serwisu)
tests/
  Materials.Domain.Tests/  Materials.Application.Tests/  Materials.IntegrationTests/  Materials.ArchitectureTests/
  Bff/Mental.Bff.Tests/  Bff/Fizjo.Bff.Tests/  Bff/Admin.Bff.Tests/  Bff/Bff.Common.Tests/
docs/
  contracts/   events.md (zdarzenia, kolejki, zdrowie), bff-materials.md (granica BFF i serwisu, zakresy, kody błędów)
  spec/        materials-domain.md (specyfikacja domeny)
  superpowers/plans/   plany (historia; aktualny: 2026-12-02-template-alignment.md)
```

Zależności między projektami pilnują testy architektury (`tests/Materials.ArchitectureTests`, `BoundaryTests` w testach BFF-ów).

## Uruchomienie lokalne

Wymagane: .NET SDK z `global.json`, Docker. Narzędzia lokalne (`dotnet-ef`, `refitter`): `dotnet tool restore`.

```
docker compose up -d                # SQL Server, RabbitMQ, Meilisearch, SeaweedFS (S3 na 8333)
dotnet tool restore
dotnet ef database update --project src/Services/Materials/Materials.Infrastructure --connection "<ConnectionStrings:Materials>"
dotnet run --project src/Services/Materials/Materials.Api
dotnet run --project src/Services/Materials/Materials.Worker
dotnet run --project src/Bff/Mental.Bff      # i/lub Fizjo.Bff, Admin.Bff
```

Serwis nie migruje bazy przy starcie. Compose jest tylko do pracy lokalnej (domyślne hasła, SeaweedFS bez ograniczeń dostępu).
Domyślne dane z compose: SQL Server `sa` / `Materials_Dev_1!` na `localhost,1433`, RabbitMQ `guest` / `guest`, klucz główny
Meilisearch `materials-dev-master-key`. Kubełek w SeaweedFS trzeba założyć ręcznie (serwis go nie zakłada).

## Konfiguracja hostów

Sekrety (hasła, klucze) tylko ze zmiennych środowiskowych albo magazynu sekretów (`Sekcja__Klucz`), nigdy z plików w repozytorium.

| Klucz | Api | Worker | Znaczenie |
|---|---|---|---|
| `ConnectionStrings:Materials` | tak | tak | baza (schemat `materials`: dane, outbox, inbox) |
| `ConnectionStrings:RabbitMq` | tak | tak | `amqp://użytkownik:hasło@host:port/vhost` (`amqps://` dla TLS); brak wartości zatrzymuje start magistrali |
| `Meilisearch:Url`, `ApiKey`, `IndexPrefix`, `TaskTimeout`, `RequestTimeout` | tak | tak | wyszukiwanie (domyślne w `appsettings.json`); Worker indeksuje |
| `Auth:Authority`, `Auth:Audiences` | tak | nie | walidacja JWT użytkownika (metadane OIDC); `Audiences` to odbiorcy serwisu |
| `Auth:SigningKey` | tylko testy i praca lokalna | nie | klucz symetryczny HS256; poza środowiskami `Development` i `Testing` serwis z nim nie wystartuje |
| `Storage:ServiceUrl`, `Bucket`, `AccessKey`, `SecretKey` | opcjonalnie | nie | magazyn plików S3 (SeaweedFS). Brak sekcji `Storage` wyłącza magazyn (serwis startuje) |
| `Storage:PublicEndpoint` | opcjonalnie | nie | adres S3 widoczny dla aplikacji (podpis adresów tymczasowych); pusty = `ServiceUrl` |

BFF-y (`Mental.Bff`, `Fizjo.Bff`, `Admin.Bff`):

| Klucz | Znaczenie |
|---|---|
| `Auth:Authority` | wystawca tokenów (wymagany) |
| `Auth:Audiences` | odbiorca BFF-a: `mental-bff`, `fizjo-bff` albo `admin-bff` |
| `Downstream:Materials:BaseAddress` | bezwzględny adres http/https serwisu (wymagany) |
| `Downstream:Materials:Resilience` | opcjonalnie: limity czasu, ponowienia, wyłącznik |

Host z brakującą albo złą wartością nie wstaje. BFF przekazuje token użytkownika bez zmian, więc ten sam token musi mieć w `aud`
**oba** odbiorców: BFF-a i serwisu (wartość z `Auth:Audiences` serwisu). Szczegóły: `docs/contracts/bff-materials.md`.

Środowisko `Testing` (testy, praca lokalna bez CIAM): `Auth:SigningKey` zastępuje metadane OIDC kluczem symetrycznym.

## Testy

```
dotnet build Materials.sln                        # 0 ostrzeżeń (TreatWarningsAsErrors)
dotnet test tests/Materials.ArchitectureTests
dotnet test tests/Materials.Domain.Tests
dotnet test tests/Materials.Application.Tests
dotnet test tests/Materials.IntegrationTests      # Docker: Testcontainers (SQL Server, RabbitMQ, Meilisearch, SeaweedFS)
dotnet test tests/Bff/Mental.Bff.Tests            # analogicznie Fizjo.Bff.Tests, Admin.Bff.Tests, Bff.Common.Tests (bez Dockera)
```

Do `dotnet test` nie przekazywać `--nologo` (platforma testowa xUnit v3 go odrzuca).

## OpenAPI i klienci BFF-ów

OpenAPI serwisu (`src/Services/Materials/Materials.Api/openapi/Materials.Api.json`) i BFF-ów (`src/Bff/{Projekt}/openapi/{Projekt}_public.json`)
są zatwierdzone w repozytorium. Test `OpenApiDocumentTests` generuje dokument z hosta testowego i porównuje go z plikiem
(końce linii bez znaczenia); ze zmienną `UPDATE_OPENAPI=1` najpierw nadpisuje plik. Po zmianie API (PowerShell; w bashu
`UPDATE_OPENAPI=1 dotnet test …`):

```
$env:UPDATE_OPENAPI=1; dotnet test --project tests/Materials.IntegrationTests --filter-class Materials.IntegrationTests.Http.OpenApiDocumentTests
dotnet refitter --settings-file src/Bff/Mental.Bff/Clients/Materials/materials.refitter     # to samo dla Fizjo.Bff i Admin.Bff
$env:UPDATE_OPENAPI=1; dotnet test --project tests/Bff/Mental.Bff.Tests --filter-class Bff.Tests.OpenApiDocumentTests   # OpenAPI BFF-a; to samo dla Fizjo i Admin
```

Test serwisu potrzebuje Dockera (host testów integracyjnych); testy BFF-ów nie.

Zatwierdzić zmienione pliki; różnica jest częścią przeglądu zmiany kontraktu.

## Uwagi wdrożeniowe

- **Zmienione klucze konfiguracji.** Zniknęły `Events:Transport` i `RabbitMq:*`; w Api i Workerze wymagane jest
  `ConnectionStrings__RabbitMq`. Manifesty wdrożeniowe trzeba zaktualizować.
- **Procesy.** Api tylko zapisuje zdarzenia do outboxa (w transakcji zmiany); na brokera wysyła je i konsumuje `Materials.Worker`.
  Bez Workera wiadomości czekają w bazie. Szczegóły i topologia kolejek: `docs/contracts/events.md`.
- **Awaria Meilisearch.** Wyszukiwanie zwraca 503 `search_unavailable`, a zapisy w Api działają. Po powrocie silnika:
  wywołać `POST /v1/editorial/search/reindex` (zakres `materials.search.reindex`) i opróżnić
  `materials-content-published_error` oraz `materials-content-withdrawn_error`.
- **Zdrowie.** Sondy opisuje sekcja „Sondy Kubernetes” niżej. Klucz sprawdzenia bazy to `sqlserver` (dawniej
  `sqlserver-catalog` i `sqlserver-activity`), doszło `migrations` — zaktualizować monitoring.
- **Migracja `Initial` została wygenerowana na nowo** (jeden kontekst, jeden schemat `materials`). Wolno ją stosować tylko na
  świeżej bazie, przed pierwszym wdrożeniem; istniejących baz sprzed wyrównania nie da się nią uaktualnić.
- **Izolacja.** Domyślny READ COMMITTED, bez RCSI. Współbieżność optymistyczna (`rowversion`) i unikalne indeksy mapowane na
  konflikty; ofiara zakleszczenia to 503 `retry_later` (`Retry-After: 1`).
- **Magazyn plików.** Kubełek zakłada wdrożenie (np. Job Kubernetes albo hook Helm przed instalacją), nigdy serwis. Obraz
  SeaweedFS jest przypięty (`chrislusf/seaweedfs:4.53`); compose nie włącza uwierzytelniania S3, więc nadaje się tylko lokalnie.
- **Odporność.** Wyłącznie mechanizmy bibliotek: komenda przegrywająca wyścig współbieżności — potok Polly v8
  (`AddResiliencePipeline`, 3 próby); Meilisearch — `AddResilienceHandler` (limity czasu, ponowienia odczytów, wyłącznik);
  konsumenci — `UseMessageRetry` MassTransit; S3 — ponowienia SDK AWS (tryb `Standard`); BFF-y —
  `AddStandardResilienceHandler`, ponowienia tylko bezpiecznych odczytów (GET, HEAD, OPTIONS), wyłącznik nie liczy
  odpowiedzi 503 serwisu.

## Sondy Kubernetes

Te same adresy w każdym hoście (stałe: `HealthTags` w serwisie, `BffHealth` w BFF-ach); bez tokenu, bez limitów żądań, poza
OpenAPI. Liveness nie sprawdza zależności, więc awaria bazy czy brokera nie restartuje podów. Co wchodzi w gotowość i
dlaczego: `docs/contracts/events.md` („Zdrowie”).

| Host | `livenessProbe` | `readinessProbe` | `startupProbe` |
|---|---|---|---|
| Api | `/health/live` | `/health/ready`: SQL Server, magazyn (gdy skonfigurowany) | `/health/startup`: migracje zastosowane |
| Worker | `/health/live` | `/health/ready`: SQL Server, RabbitMQ | `/health/startup`: migracje zastosowane |
| BFF-y | `/health/live` | `/health/ready`: bez zależności (serwis obsługuje wyłącznik) | brak — gotowość obejmuje start |

Api i Worker (port kontenera `8080`):

```yaml
startupProbe:
  httpGet: { path: /health/startup, port: 8080 }
  periodSeconds: 5
  failureThreshold: 60        # do 5 min na zastosowanie migracji przez wdrożenie
livenessProbe:
  httpGet: { path: /health/live, port: 8080 }
  periodSeconds: 10
  timeoutSeconds: 2
  failureThreshold: 3
readinessProbe:
  httpGet: { path: /health/ready, port: 8080 }
  periodSeconds: 10
  timeoutSeconds: 5
  failureThreshold: 3
```

BFF-y (`Mental.Bff`, `Fizjo.Bff`, `Admin.Bff`):

```yaml
livenessProbe:
  httpGet: { path: /health/live, port: 8080 }
  periodSeconds: 10
  timeoutSeconds: 2
  failureThreshold: 3
readinessProbe:
  httpGet: { path: /health/ready, port: 8080 }
  periodSeconds: 5
  timeoutSeconds: 2
  failureThreshold: 3
```
