# Kontrakt BFF ↔ serwis materiałów

Obowiązuje od wyrównania do wzorca organizacji (plan `docs/superpowers/plans/2026-12-02-template-alignment.md`; granica
BFF ↔ serwis pochodzi z planu `2026-12-01-ddd-restructure-and-bff.md`).
Ten dokument opisuje zasady; **lista endpointów, parametrów, kształtów odpowiedzi i wymaganych zakresów jest wyłącznie
w dokumencie OpenAPI** `src/Services/Materials/Materials.Api/openapi/Materials.Api.json` (generowanym przy budowaniu i zatwierdzanym w repozytorium).
Klient BFF-a (Refit/Refitter) generuje się z tego pliku. Tu nie powielamy listy endpointów.

## Kto za co odpowiada

| Sprawa | Serwis materiałów | BFF |
|---|---|---|
| Kto woła | tylko BFF-y (izolacja sieciowa po stronie wdrożenia) | aplikacja mobilna / panel |
| Tożsamość | waliduje JWT użytkownika sam (`Auth:Authority`, `Auth:Audiences`); użytkownik **wyłącznie** z `sub`; nigdy z treści, ścieżki ani nagłówków | waliduje token użytkownika i przekazuje go **bez zmian** w `Authorization: Bearer …` |
| Uprawnienia | rozstrzyga po zakresach (`scope`), także reguły obiegu | może sprawdzić wcześniej dla wygody UI, ale nie zastępuje serwisu |
| Experience | wymagany parametr `experience` (kod ze słownika) — filtr treści, nie granica bezpieczeństwa | każdy BFF experience podaje **zawsze swój stały kod** (konfiguracja BFF-a); klient końcowy nie może go zmienić |
| Język | wymagany parametr `language` (kod ze słownika); serwis nie czyta `Accept-Language` | ustala język z `Accept-Language` / ustawień użytkownika i podaje go jako `language` |
| ETag / 304, `Cache-Control`, `Vary` | brak dla odczytów czytelnika | liczy ETag z **własnej** odpowiedzi, odpowiada 304, ustawia `Cache-Control`/`Vary` |
| `If-Match` przy zapisie redakcyjnym | zostaje: `rowVersion` wersji (ochrona przed równoczesną edycją to reguła domeny); brak → 428, zły → 400, nieaktualny → 409 | przekazuje `ETag`/`If-Match` panelu bez zmian |
| Błędy | `application/problem+json` z `code` (422 także `errors[]`) | przekazuje status i treść problemu **bez zmian**; serwis niedostępny → 503, przekroczony czas → 504 |
| Kształty ekranów | nie (API domenowe) | składa odpowiedzi pod ekrany |

## Uwierzytelnienie

- Token: JWT użytkownika z CIAM. Serwis sprawdza podpis (klucze z metadanych OIDC `Auth:Authority`), wystawcę, odbiorcę
  (jeden z `Auth:Audiences`) i ważność. `Auth:SigningKey` (klucz symetryczny, tylko HS256) istnieje wyłącznie dla testów
  i pracy lokalnej: poza środowiskami `Development` i `Testing` serwis z nim nie wystartuje.
- Każdy endpoint wymaga uwierzytelnienia (polityka domyślna); bez tokenu albo ze złym tokenem → 401 `unauthorized`.
  Wyjątek: sprawdzenia zdrowia dla platformy (poza `/v1` i poza OpenAPI): liveness = `/health/live` (tylko proces),
  readiness = `/health/ready` (SQL Server i magazyn plików, gdy skonfigurowany; broker i Meilisearch nie wpływają),
  startup = `/health/startup` (schemat zmigrowany), monitoring = `/health` (SQL Server, migracje, magazyn, Meilisearch,
  RabbitMQ; niezdrowe lub zdegradowane → 503). BFF-y wystawiają `/health/live` i `/health/ready` bez sprawdzania serwisu.
  Szczegóły: `docs/contracts/events.md`.
- Użytkownik to claim `sub`. Endpointy `/v1/me/…` bez `sub` (albo z `sub` dłuższym niż 64 znaki) → 401 `unauthorized`.
  Zakresy redakcji wymagają `sub` (działający użytkownik trafia do dziennika obiegu); bez niego → 403 `forbidden`.
  Odczyty `/v1/catalog/…` nie potrzebują `sub`.

## Zakresy

Claim `scope`, wartości rozdzielone spacją (może być kilka claimów `scope`); porównanie dokładne, z rozróżnianiem wielkości
liter. Brak wymaganego zakresu → 403 `forbidden`. Wymagany zakres każdej operacji jest w OpenAPI (`x-required-scopes`
operacji i opis operacji). Obsługiwany jest wyłącznie claim `scope` — zakresy w `scp` (lista JSON, np. Entra ID) nie są
czytane, więc taki token dostaje 403 (serwis zamyka się bezpiecznie); CIAM musi wydawać `scope`.

| Zakres | Do czego |
|---|---|
| `materials.catalog.read` | odczyty czytelnika `/v1/catalog/…` |
| `materials.activity` | dane użytkownika `/v1/me/…` (odczyty i zapis zdarzeń) |
| `materials.content.read` | każdy endpoint `/v1/editorial/…` (odczyty panelu; wymagany także obok zakresów zapisu) i przejścia obiegu |
| `materials.content.write` | tworzenie materiałów i kursów, nowe wersje, zapis szkicu; w obiegu: wysłanie do recenzji |
| `materials.content.review` | w obiegu: zatwierdzenie i odrzucenie |
| `materials.content.publish` | w obiegu: publikacja, cofnięcie zatwierdzonej do szkicu, wycofanie opublikowanej |
| `materials.content.delete` | usunięcie materiału albo kursu |
| `materials.dictionaries.write` | zmiany słowników (tagi, osoby, pojęcia, experience, języki) |
| `materials.search.reindex` | przebudowa indeksu wyszukiwania (**decyzja R4b, do potwierdzenia w CIAM** — plan nie przewidywał tego zakresu) |

Reguły obiegu w domenie operują na uprawnieniach wynikających z zakresów: zapis szkicu i wysłanie do recenzji — `write`,
zatwierdzenie i odrzucenie — `review`, publikacja, cofnięcie do szkicu i wycofanie — `publish`, usunięcie materiału albo
kursu — `delete`; brak → 403 `forbidden`. Polityka zakresu na endpoincie jest pierwszą linią (przejście wymaga na
endpoincie tylko `materials.content.read`, bo potrzebne uprawnienie zależy od przejścia). Zmiany słowników sprawdza
wyłącznie polityka endpointu (nie są częścią obiegu).

Przebudowa indeksu wyszukiwania ma własny zakres `materials.search.reindex` (decyzja R4b, oczekuje potwierdzenia w CIAM);
z dawnych ról dostaje go tylko operator.

### Mapowanie dawnych ról (D5) na zakresy — do konfiguracji CIAM

| Dawna rola | Zakresy |
|---|---|
| czytelnik | `materials.catalog.read`, `materials.activity` |
| autor | `materials.content.read`, `materials.content.write` |
| recenzent | `materials.content.read`, `materials.content.review` |
| redaktor | autor + `materials.content.publish`, `materials.dictionaries.write` |
| operator | redaktor + `materials.content.review`, `materials.content.delete`, `materials.search.reindex` |

Zakresy są niezależne, więc da się nadać zestawy, których role nie wyrażały (np. publikacja bez zapisu).

## Wymagane parametry

| Ścieżki | `experience` | `language` |
|---|---|---|
| `/v1/catalog/…` (wszystkie, także `POST …/contents/batch`) | wymagany | wymagany |
| `/v1/me/…` odczyty | wymagany | wymagany |
| `POST /v1/me/events` | wymagany | nie dotyczy (ignorowany) |
| `/v1/editorial/…` | nie dotyczy | nie dotyczy (`language` bywa zwykłym filtrem listy) |

- Oba to parametry zapytania (query string), kody ze słowników (`/v1/editorial/experiences`, `/v1/editorial/languages`):
  małe litery, cyfry i `-`. Nowy kod w słowniku działa od razu, bez wdrożenia.
- Brak, pusta wartość, zły format albo kod spoza słownika → 400 `invalid_experience` / 400 `invalid_language`.
  Powtórzony parametr to wartości połączone przecinkiem (np. `mental,fizjo`), czyli nieznany kod.
- Reguła widoczności treści nie zmieniła się: widać materiał (kurs) opublikowany w języku `language` i przypisany do
  `experience`.

## Kody błędów i ich kolejność

Każdy błąd to `application/problem+json` (RFC 7807) z członem `code`; 422 `validation_failed` ma też `errors[]`
(`code`, `message`, opcjonalnie `line`, `field`); niektóre 409 niosą `errors[]` i pola dodatkowe. Pełna lista statusów
operacji jest w OpenAPI.

Gdy żądanie ma kilka błędów naraz, odpowiedź opisuje pierwszy z tej listy:

1. uwierzytelnienie i zakres (middleware): 401 `unauthorized`, 403 `forbidden`;
2. ciało żądania (przed filtrami akcji, jak dotąd): typ treści inny niż JSON → 415 `unsupported_media_type`, brak
   wymaganego ciała albo nieczytelny JSON → 400 `bad_request`, za duże ciało → 413 `payload_too_large`;
3. nieczytelna wartość parametru zapytania lub trasy innego niż `experience` i `language` (np. `limit=abc`, pusta
   liczba, powtórzona liczba) → 400 `bad_request`;
4. `If-Match` przy zapisie wersji: brak → 428 `if_match_required`, nieczytelny → 400 `invalid_if_match`;
5. `/v1/me/…` bez `sub` → 401 `unauthorized` (pierwszy strażnik przypadku użycia);
6. `experience` → 400 `invalid_experience`;
7. `language` (odczyty) → 400 `invalid_language`;
8. reguły przypadku użycia: 400 (`invalid_parameter`, `invalid_cursor`, …), 404 `not_found`, 409 (`invalid_transition`,
   `concurrency_conflict`, …), 403 `forbidden` z obiegu, 422 `validation_failed`;
9. 503 `retry_later` (ofiara zakleszczenia, `Retry-After: 1`), 503 `search_unavailable` (`Retry-After: 5`),
   500 `internal_error`.

Kolejność pilnują testy `tests/Materials.IntegrationTests/Http/ErrorPrecedenceTests.cs` i `BindingParityTests.cs`.

## Co musi dodać BFF

- **Stały `experience`** z konfiguracji BFF-a w każdym wywołaniu `/v1/catalog/…` i `/v1/me/…`.
- **Negocjację języka**: z `Accept-Language` klienta / ustawień użytkownika wybrać jeden kod ze słownika i podać jako
  `language`.
- **ETag / 304 / `Cache-Control` / `Vary`** odczytów czytelnika, liczone z odpowiedzi BFF-a (wcześniej robił to serwis:
  silny ETag z treści szczegółów materiału i kursu, 304 na pasujące `If-None-Match` także `W/"…"` i `*`,
  `Cache-Control: private, no-cache`, `Vary: Accept-Language, Authorization`).
- Przekazywanie tokenu użytkownika bez zmian, statusów i problemów serwisu bez zmian; 503/504 przy niedostępności i
  przekroczeniu czasu.

## BFF-y w tym repozytorium

Każde experience ma własny BFF, a panel redakcyjny — swój:

| Projekt | Ścieżki BFF-a | Ścieżki serwisu | `experience` | Odbiorca tokenu |
|---|---|---|---|---|
| `src/Bff/Mental.Bff` | `/v1/materials/…`, `/v1/materials/me/…` | `/v1/catalog/…`, `/v1/me/…` | `mental` (stała hosta) | `mental-bff` |
| `src/Bff/Fizjo.Bff` | `/v1/materials/…`, `/v1/materials/me/…` | `/v1/catalog/…`, `/v1/me/…` | `fizjo` (stała hosta) | `fizjo-bff` |
| `src/Bff/Admin.Bff` | `/v1/materials/editorial/…` | `/v1/editorial/…` | nie dotyczy | `admin-bff` |

Każdy BFF to osobny projekt MVC (jak `Example.Bff` wzorca): własne `Controllers/`, własny klient serwisu w
`Clients/Materials/` i własny `Program.cs`; konfiguracja w `appsettings.json` (`Auth:Authority`, `Auth:Audiences`,
`Downstream:Materials:BaseAddress`, opcjonalnie `Downstream:Materials:Resilience`). Akcja kontrolera to jedno wywołanie
wygenerowanego klienta i `ToActionResult` — bez logiki, walidacji i własnego parsowania parametrów. Wspólny kod techniczny
jest w małej bibliotece `src/Bff/Bff.Common` **bez kontrolerów i bez wywołań serwisu**: uwierzytelnienie
(`AddBffDefaults`/`UseBffDefaults`), rejestracja klienta (`AddDownstreamApi<T>(…).AddUserTokenForwarding()`), odpowiedź
klienta jako wynik akcji (`ToActionResult`, `ToActionResultWithETag`), język z `Accept-Language` (`RequestLanguage`),
kody problemów BFF-a i dokument OpenAPI BFF-a. BFF-y nie mają bazy i nie odwołują się do żadnego projektu serwisu (także
`Materials.Contracts`) — pilnują tego testy `BoundaryTests` w `tests/Bff/{Projekt}.Tests`.

- **Klient serwisu:** `Clients/Materials/materials.refitter` → `Clients/Materials/Generated/IMaterialsApi.cs`, generowany
  narzędziem Refitter (lokalne narzędzie z `dotnet-tools.json`) z tego dokumentu OpenAPI: typowane DTO
  (`generateContracts`, nieznane pola zostają w `AdditionalProperties`), metody zwracają `IApiResponse<T>`. Mental i Fizjo
  biorą ścieżki `/v1/catalog/` i `/v1/me/`, Admin — `/v1/editorial/`. Po zmianie API serwisu:
  `dotnet refitter --settings-file src/Bff/{Projekt}/Clients/Materials/materials.refitter` i zatwierdzić wynik; test
  `GeneratedClientTests` projektu testów BFF-a nie przechodzi, gdy zatwierdzony klient różni się od wygenerowanego.
- **Dokument OpenAPI BFF-a:** publiczny dokument `src/Bff/{Projekt}/openapi/{Projekt}_public.json` generowany przy
  budowaniu (`src/Bff/OpenApiDocument.targets`); po zmianie API BFF-a:
  `dotnet build src/Bff/{Projekt} --no-incremental -p:UpdateOpenApiDocument=true` i zatwierdzić plik (test
  `OpenApiDocumentTests`). Dokumentu wewnętrznego (`_internal`) nie ma — BFF-y nie mają API dla innych experience.
- **Odpowiedzi:** sukces — status serwisu i typowana treść (204 bez treści; nieznane pola zostają). `null` jest pomijany
  tylko w odpowiedziach czytelnika (Mental, Fizjo — tak jak serwis w `/v1/catalog` i `/v1/me`); Admin.Bff oddaje `null`
  tak, jak zapisał go serwis. Problem serwisu — status, `Content-Type` i treść **bez zmian**. Przechodzą nagłówki `ETag`
  (wersja redakcyjna), `Retry-After` i `WWW-Authenticate`; `Location` utworzonego zasobu (201) jest tłumaczony na adres
  BFF-a (np. `/v1/editorial/versions/{id}` → `/v1/materials/editorial/versions/{id}`).
- **Ciało żądania** (batch, zdarzenia, zapisy redakcji) BFF wiąże do typu z wygenerowanego klienta i wysyła serwisowi jako
  JSON. Błędy, które BFF zgłasza sam, zanim zawoła serwis, mają kształt problemu serwisu `{ status, code }` (bez członu
  `errors`, który w kontrakcie jest listą błędów 422): nieczytelny JSON, brak ciała albo nieczytelna wartość zapytania → 400
  `bad_request`, inny typ treści → 415 `unsupported_media_type`, ciało ponad limit → 413 `payload_too_large`.
- **Wymagane pola zdarzeń (Mental, Fizjo):** w `POST …/me/events` ciało bez `events` albo zdarzenie bez `clientEventId`,
  `type` lub `occurredAt` (także `occurredAt: null`) to 400 `bad_request` od BFF-a — serwis nie jest wołany, więc
  zdarzenie nie trafia do niego z wartością domyślną (np. czasem z roku 1). Serwis dla tego samego ciała odpowiada 400
  `invalid_batch`: status jest ten sam, kod — `bad_request`. BFF-y czytelnika wymagają w ciałach żądań pól z listy
  `required` OpenAPI (`RejectBodiesWithoutRequiredMembers` z `Bff.Common`).
- **Admin.Bff:** `If-Match` panelu przechodzi do serwisu bez zmian (brak → 428 od serwisu), `ETag` odczytu i zapisu
  wersji wraca bez zmian; parametr `language` list redakcji to zwykły filtr zapytania (nie `Accept-Language`). Brak pola
  wymaganego w zapisie redakcji rozstrzyga serwis (422 `validation_failed` z `errors[]`), nie BFF.
- **Token — wymaganie wobec CIAM:** BFF przekazuje token klienta **bez zmian**, więc ten sam token musi mieć w `aud`
  **oba** odbiorców: BFF-a (`mental-bff`, `fizjo-bff` albo `admin-bff`) i serwisu (wartość z `Auth:Audiences` serwisu). Token tylko
  dla BFF-a dostaje 401 od serwisu (przekazane klientowi z `WWW-Authenticate`), token tylko dla serwisu — 401 od BFF-a.
- **Konfiguracja sprawdzana przy starcie:** `Auth:Authority`, `Auth:Audiences` oraz `Downstream:Materials:BaseAddress`
  (bezwzględny adres http/https) — host z brakującą albo złą wartością nie wstaje. `Auth:SigningKey` (klucz testowy)
  tylko w `Development`/`Testing`. Sekcja `Downstream:Materials:Resilience` jest opcjonalna.
- **Limit ciała żądania:** `POST …/me/events` 1 MiB jak w serwisie (`[RequestSizeLimit]` akcji); pozostałe — domyślny
  limit Kestrela. Przekroczenie → 413 `payload_too_large` od BFF-a.
- **Experience:** parametry `experience`/`experiences` od klienta są **ignorowane** (akcje nie mają takiego parametru, a
  experience to stała hosta, np. `MentalExperience.Code`).
- **Język:** wyłącznie z `Accept-Language`: jeden kod `^[a-z0-9-]{1,10}$` (bez listy — także dwóch nagłówków — wag,
  wielkich liter, `*`). Gdy nagłówek tych reguł nie spełnia, BFF podaje serwisowi pusty `language`, więc 400
  `invalid_language` wystawia serwis. Parametr `language` od klienta jest ignorowany.
- **Wartości zapytania:** MVC wiąże parametry akcji, klient Refit przekazuje je dalej. Nieczytelna liczba (`limit=abc`) to
  400 `bad_request` BFF-a (`{ status, code }`, bez `errors`), zanim serwis zostanie zawołany (także przy braku zakresu albo
  nierozpoznanym języku); powtórzony parametr tekstowy — pierwsza wartość.
- **ETag:** `GET /v1/materials/contents/{slug}` i `GET /v1/materials/courses/{slug}` — silny ETag z ciała odpowiedzi
  BFF-a, 304 na pasujące `If-None-Match` (także `W/"…"`, lista, `*`), `Cache-Control: private, no-cache`,
  `Vary: Accept-Language, Authorization` (experience nie jest w `Vary`, bo nie pochodzi z żądania).
- **Błędy BFF-a:** 401 `unauthorized` (token bez odbiorcy BFF-a, zły podpis, brak), 404 `not_found` (nieznana ścieżka),
  503 `downstream.unavailable`, 504 `downstream.timeout`. Zakresy sprawdza wyłącznie serwis (jego 403 przechodzi).
- **Odporność:** `Microsoft.Extensions.Http.Resilience`, potok standardowy (limit czasu próby 10 s, całości 30 s, wyłącznik,
  do 3 ponowień z wykładniczym odstępem); ponowienia wyłącznie dla bezpiecznych odczytów (GET, HEAD, OPTIONS) — POST, PUT
  i DELETE trafiają do serwisu najwyżej raz (także `POST …/contents/batch`, choć jest odczytem). Ponowienia liczą błędy
  połączenia, przekroczenia czasu i 5xx/408/429 (także 503 `retry_later`/`search_unavailable` serwisu; jeśli ponowienia
  się wyczerpią, klient dostaje ostatnią odpowiedź serwisu z `Retry-After`). **Wyłącznik** (jeden na klienta serwisu)
  liczy wyłącznie błędy połączenia, przekroczenia czasu i 500/502/504 — 503, którym odpowiada serwis (np.
  `search_unavailable` przy niedostępnej wyszukiwarce), go nie otwiera, więc nie odcina pozostałych odczytów. Limity czasu
  obejmują nagłówki odpowiedzi; ciało czyta klient Refit.

### Miejsce rozszerzenia: składanie ekranów

BFF-y niczego nie składają — przekazują identyfikatory mediów, testów (quizów) i ćwiczeń tak, jak podaje je serwis
(np. `followUps`, `references`, kody w `body`). Gdy powstaną rejestr mediów i serwisy testów i ćwiczeń, składanie
dochodzi w kontrolerach BFF-a experience jako **osobne endpointy ekranów** (np. `/v1/materials/screens/content/{slug}`),
które równolegle wołają serwis materiałów i pozostałe serwisy (wzorzec: `PartialResponseFetcher`, część z własnym limitem
czasu, wynik każdej części `ok`/`forbidden`/`unavailable`/`timeout`). Istniejące endpointy `/v1/materials/…` zostają
przekazaniem. Klienci kolejnych serwisów: osobny plik `.refitter` w `Clients/<Serwis>/` i osobna rejestracja
`AddDownstreamApi<I…Api>(…, "<Serwis>").AddUserTokenForwarding()`.

## Dokument OpenAPI

- Plik: `src/Services/Materials/Materials.Api/openapi/Materials.Api.json` (OpenAPI 3.0, jeden dokument serwisu). Generuje go
  `Microsoft.AspNetCore.OpenApi` z `Microsoft.Extensions.ApiDescription.Server` przy każdym `dotnet build` projektu
  `src/Services/Materials/Materials.Api` (dokumentacja XML kontrolerów i typów wchodzi do opisów).
- `operationId` = `{Kontroler}_{Akcja}` (bez sufiksu `Controller`), stabilne i unikalne — z nich powstają nazwy metod klienta.
- Schemat bezpieczeństwa `Bearer` (JWT) na każdej operacji, wymagane zakresy w `x-required-scopes`; zapis wersji ma
  wymagany nagłówek `If-Match`, odczyt, utworzenie i zapis wersji zwracają nagłówek `ETag`.
- `required` w schematach mówi prawdę: pole nullowalne nie jest wymagane (serwis pomija `null` w odpowiedziach
  czytelnika i w błędach), a pola żądań, których brak serwis odrzuca, są wymagane i nienullowalne.
- Plik jest taki sam na każdym systemie (LF, opisy bez końców linii systemu).
- Każdy build zapisuje dokument do `src/Services/Materials/Materials.Api/obj/openapi/Materials.Api.json`; test `OpenApiDocumentTests` nie przechodzi,
  gdy zatwierdzony plik różni się od niego bajt w bajt. Po zmianie API odświeżyć zatwierdzoną kopię:

  ```
  dotnet build src/Services/Materials/Materials.Api --no-incremental -p:UpdateOpenApiDocument=true
  ```

  i zatwierdzić zmieniony `src/Services/Materials/Materials.Api/openapi/Materials.Api.json` (różnica pliku jest częścią przeglądu zmiany kontraktu).
