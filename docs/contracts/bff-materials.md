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
| `If-Match` przy zapisie redakcyjnym | zostaje: `rowVersion` wersji (ochrona przed równoczesną edycją: nieaktualny odrzucany od razu, zapis równoczesny wychwytuje żeton współbieżności bazy); brak → 428, zły → 400, nieaktualny → 409 | przekazuje `ETag`/`If-Match` panelu bez zmian |
| Błędy | `application/problem+json`; błędy domeny, nagłówków i wiązania żądania z `code` (422 i 400 `bad_request` także `errors[]`), pozostałe błędy frameworka bez `code` | przekazuje status i treść problemu **bez zmian**; serwis niedostępny → 503, przekroczony czas → 504 |
| Kształty ekranów | nie (API domenowe) | składa odpowiedzi pod ekrany |

## Uwierzytelnienie

- Token: JWT użytkownika z CIAM. Serwis sprawdza podpis (klucze z metadanych OIDC `Auth:Authority`), wystawcę, odbiorcę
  (jeden z `Auth:Audiences`) i ważność. `Auth:SigningKey` (klucz symetryczny, tylko HS256) istnieje wyłącznie dla testów
  i pracy lokalnej: poza środowiskami `Development` i `Testing` serwis z nim nie wystartuje.
- Każdy endpoint wymaga uwierzytelnienia (polityka domyślna); bez tokenu albo ze złym tokenem → 401 `unauthorized`.
  Wyjątek: sprawdzenia zdrowia dla platformy (poza `/v1` i poza OpenAPI): liveness = `/health` (tylko proces),
  readiness = `/healthz` (SQL Server i magazyn plików, gdy skonfigurowany; broker i Meilisearch nie
  wpływają; niezdrowe → 503). BFF-y wystawiają `/health` i `/healthz` bez sprawdzania serwisu.
  Szczegóły: `docs/contracts/events.md`.
- Użytkownik to claim `sub`. Endpointy `/v1/me/…` bez `sub` (albo z `sub` dłuższym niż 64 znaki) → 401 `unauthorized`.
  Zakresy redakcji wymagają `sub` (działający użytkownik trafia do dziennika obiegu); bez niego → 403 `forbidden`.
  Odczyty `/v1/catalog/…` nie potrzebują `sub`.

## Zakresy

Claim `scope`, wartości rozdzielone spacją (może być kilka claimów `scope`); porównanie dokładne, z rozróżnianiem wielkości
liter. Brak wymaganego zakresu → 403 `forbidden`. Obsługiwany jest wyłącznie claim `scope` — zakresy w `scp` (lista JSON, np. Entra ID) nie są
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
  Przy braku i złym formacie odpowiedź niesie też `errors[]` z polem `experience` / `language` i kodem `invalid_value`
  (reguła formatu kodu).
- Pozostałe kody słownikowe w żądaniu (kod i język w trasie słowników, `language` nowej wersji i filtrów list redakcji,
  filtr `tag` list i wyszukiwania czytelnika): zły format → 422 `validation_failed` z polem (`code`, `language`, `tag`)
  i kodem `invalid_value`; poprawny kod, którego nie ma, to nadal 404 / pusta lista / 422 `unknown_language`.
  Powtórzony parametr to wartości połączone przecinkiem (np. `mental,fizjo`), czyli nieznany kod.
- Stronicowanie list: `limit` od 1 do 50, domyślnie 20 (słowniki redakcji: do 200, domyślnie 50; `/v1/me/continue`:
  domyślnie 10). Wartość spoza zakresu → 400 `invalid_parameter` — serwis jej nie przycina. `cursor` (i `since`
  synchronizacji) jest nieprzezroczysty: to klucz sortowania ostatniej pozycji strony; nieczytelny, z innej listy albo z
  innego sortowania → 400 `invalid_cursor`.
- Reguła widoczności treści nie zmieniła się: widać materiał (kurs) opublikowany w języku `language` i przypisany do
  `experience`.

## Kody błędów i ich kolejność

Każdy błąd to `application/problem+json` (RFC 7807, `ProblemDetails`). Błąd przypadku użycia i nagłówka `If-Match`
ma człon `code`; 422 `validation_failed` ma też `errors[]` (`code`, `message`, `line`, `field` — dwa ostatnie mogą być
`null`); niektóre 409 niosą `errors[]` i pola dodatkowe. Żądanie, którego nie da się odczytać (wiązanie MVC), to
400 `bad_request` z `errors[]` w tym samym kształcie (`code` pozycji to `invalid_value`, `field` — nazwa parametru albo
ścieżka w ciele, np. `events[0].type`; `null`, gdy błąd dotyczy całego ciała; `message` to tekst serwisu po polsku —
dla ciała JSON jeden stały, bo czytnik JSON podaje przyczynę tylko razem z nazwami typów .NET). Pozostałe
błędy zgłaszane przez sam framework (uwierzytelnienie, zakres, routing, typ i rozmiar ciała, nieobsłużony wyjątek) to
zwykły `ProblemDetails` bez `code` — rozpoznaje się je po statusie.

Wymagalność ma dwa poziomy i każdy ma jedną odpowiedź: brak pola wymaganego w ciele JSON (pola `required` w OpenAPI)
odrzuca wiązanie — 400 `bad_request`; pole obecne, ale puste albo `null`, oraz parametry `experience`, `language` i
nagłówek `If-Match` ocenia przypadek użycia własnym kodem (422 `validation_failed`, 400 `invalid_experience` /
`invalid_language`, 428 `if_match_required`).

Gdy żądanie ma kilka błędów naraz, odpowiedź opisuje pierwszy z tej listy:

1. uwierzytelnienie i zakres (middleware): 401, 403;
2. ciało żądania: typ treści inny niż JSON → 415, za duże ciało → 413;
3. wiązanie MVC (`[ApiController]`): brak wymaganego ciała albo wymaganego pola ciała, nieczytelny JSON albo nieczytelna
   wartość parametru zapytania lub trasy (np. `limit=abc`) → 400 `bad_request`; pusta wartość (`limit=`) to brak
   parametru, a z powtórzonego parametru brana jest pierwsza wartość;
4. `If-Match` przy zapisie wersji: brak → 428 `if_match_required`, nieczytelny → 400 `invalid_if_match`;
5. `/v1/me/…` bez `sub` → 401 `unauthorized` (pierwszy strażnik przypadku użycia);
6. `experience` → 400 `invalid_experience`;
7. `language` (odczyty) → 400 `invalid_language`;
8. reguły przypadku użycia: 400 (`invalid_parameter`, `invalid_cursor`, …), 404 `not_found`, 409 (`invalid_transition`,
   `concurrency_conflict`, …), 403 `forbidden` z obiegu, 422 `validation_failed`;
9. 503 `retry_later` (błąd przejściowy bazy, np. zakleszczenie, którego nie usunęły ponowienia serwisu; `Retry-After: 1`), 503 `search_unavailable` (`Retry-After: 5`),
   500 (bez `code`).

Kolejność pilnuje test `tests/Materials.IntegrationTests/Http/ErrorPrecedenceTests.cs`.

## Co musi dodać BFF

- **Stały `experience`** z konfiguracji BFF-a w każdym wywołaniu `/v1/catalog/…` i `/v1/me/…`.
- **Język**: jeden kod ze słownika podany jako `language`. BFF-y tego repozytorium biorą go wprost z `Accept-Language`
  (dokładnie jeden kod, bez negocjacji listy i wag — reguła niżej, w „Język”).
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
`Downstream:Materials:BaseAddress`, opcjonalnie `Downstream:Materials:Resilience`). Każdy BFF jest samodzielny — nie ma
wspólnej biblioteki: `Program.cs` wprost konfiguruje JWT, klienta Refit z przekazywaniem tokenu
(wbudowane `AddHeaderPropagation` dla `Authorization`) i odpornością, problemy (`AddProblemDetails`), sondy, dokument OpenAPI i filtr
`DownstreamExceptionFilter`. Akcja kontrolera zwraca DTO z wywołania wygenerowanego klienta; nagłówki i status ustawia
jawnie tylko tam, gdzie są potrzebne (`ETag`, 201 z `Location`, 200/201 upsertu, ETag/304 szczegółów czytelnika) — bez
logiki, walidacji i własnego parsowania parametrów. BFF-y nie mają bazy i nie odwołują się do żadnego projektu (także
`Materials.Contracts`) — pilnują tego testy `BoundaryTests` w `tests/Bff/{Projekt}.Tests`.

- **Klient serwisu:** `Clients/Materials/materials.refitter` → `Clients/Materials/Generated/IMaterialsApi.cs`, generowany
  narzędziem Refitter (lokalne narzędzie z `dotnet-tools.json`) z tego dokumentu OpenAPI: typowane DTO
  (`generateContracts`, nieznane pola zostają w `AdditionalProperties`), metody zwracają `Task<T>` i rzucają wyjątek przy błędzie
  (`returnIApiResponse: false`); operacje, których akcja potrzebuje nagłówków albo statusu serwisu, mają w
  `responseTypeOverride` typ `IApiResponse<T>`. Mental i Fizjo
  biorą ścieżki `/v1/catalog/` i `/v1/me/`, Admin — `/v1/editorial/`. Po zmianie API serwisu:
  `dotnet refitter --settings-file src/Bff/{Projekt}/Clients/Materials/materials.refitter` i zatwierdzić wynik; test
  `GeneratedClientTests` projektu testów BFF-a nie przechodzi, gdy zatwierdzony klient różni się od wygenerowanego.
- **Dokument OpenAPI BFF-a:** generowany w locie (`/openapi/public.json`) i przeglądany w Scalarze (`/scalar`), tylko przy
  `OpenApi:Enabled=true`. W repozytorium jest tylko dokument Admin BFF (`src/Web/materials-editorial/openapi/admin-bff.json`), bo
  powstają z niego typy panelu; test `OpenApiDocumentTests` nie przechodzi, gdy plik się zestarzeje (`UPDATE_OPENAPI=1` go odświeża).
- **Odpowiedzi:** sukces — status serwisu i typowana treść (204 bez treści; nieznane pola zostają). `null` jest pomijany
  tylko w odpowiedziach czytelnika (Mental, Fizjo — tak jak serwis w `/v1/catalog` i `/v1/me`); Admin.Bff oddaje `null`
  tak, jak zapisał go serwis. Problem serwisu (`ApiException` klienta) — status, `Content-Type` i treść **bez zmian**,
  razem z nagłówkami `Retry-After` i `WWW-Authenticate`; brak odpowiedzi serwisu → 503, przekroczony
  czas → 504 (filtr `DownstreamExceptionFilter`). `ETag` wersji redakcyjnej przechodzi bez zmian;
  `Location` utworzonego zasobu (201) wskazuje trasę BFF-a (np. `/v1/materials/editorial/versions/{id}`).
- **Ciało żądania** (batch, zdarzenia, zapisy redakcji) BFF wiąże do typu z wygenerowanego klienta i wysyła serwisowi jako
  JSON. Błędy, które BFF zgłasza sam, zanim zawoła serwis, to zwykły `ProblemDetails` frameworka (bez `code` i bez członu
  `errors`, który w kontrakcie jest listą błędów 422): nieczytelny JSON, brak ciała albo nieczytelna wartość zapytania → 400,
  inny typ treści → 415, ciało ponad limit → 413.
- **Wymagane pola zdarzeń (Mental, Fizjo):** BFF nie sprawdza pól wymaganych. W `POST …/me/events` ciało bez `events`
  albo zdarzenie bez `clientEventId`, `type` lub `occurredAt` trafia do serwisu z brakującym polem jako `null` (pola
  wymagane żądań są w OpenAPI nullowalne, więc wygenerowany klient nie podstawia wartości domyślnej, np. czasu z roku 1),
  a BFF przekazuje odpowiedź serwisu: 400 `invalid_batch` z `errors[]` (pole, np. `events[2].type`, kod `required`).
- **Admin.Bff:** `If-Match` panelu przechodzi do serwisu bez zmian (brak → 428 od serwisu), `ETag` odczytu i zapisu
  wersji wraca bez zmian; parametr `language` list redakcji to zwykły filtr zapytania (nie `Accept-Language`). Brak pola
  wymaganego w zapisie redakcji rozstrzyga serwis (422 `validation_failed` z `errors[]`), nie BFF.
- **Admin.Bff i panel:** panel redakcyjny (`src/Web/materials-editorial`) woła BFF z przeglądarki, z innej domeny; dopuszczone
  domeny podaje `Cors:AllowedOrigins`. Lista materiałów oddaje `experiences` i `isStale` każdej wersji, szczegóły wersji kursu
  tytuły lekcji, a „gdzie użyto” id materiału albo kursu do zbudowania odnośnika.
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
  400 BFF-a (bez `code` i `errors`), zanim serwis zostanie zawołany (także przy braku zakresu albo
  nierozpoznanym języku); powtórzony parametr tekstowy — pierwsza wartość.
- **ETag:** `GET /v1/materials/contents/{contentId}` i `GET /v1/materials/courses/{courseId}` — silny ETag z ciała odpowiedzi
  BFF-a, 304 na pasujące `If-None-Match` (także `W/"…"`, lista, `*`), `Cache-Control: private, no-cache`,
  `Vary: Accept-Language, Authorization` (experience nie jest w `Vary`, bo nie pochodzi z żądania).
- **Błędy BFF-a:** 401 (token bez odbiorcy BFF-a, zły podpis, brak), 404 (nieznana ścieżka), 503, 504 — zwykły
  `ProblemDetails` frameworka, bez członu `code` (`code` mają tylko błędy przekazane z serwisu). Zakresy sprawdza wyłącznie serwis (jego 403 przechodzi).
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
dochodzi w kontrolerach BFF-a experience jako **osobne endpointy ekranów** (np. `/v1/materials/screens/content/{contentId}`),
które równolegle wołają serwis materiałów i pozostałe serwisy (wzorzec: `PartialResponseFetcher`, część z własnym limitem
czasu, wynik każdej części `ok`/`forbidden`/`unavailable`/`timeout`). Istniejące endpointy `/v1/materials/…` zostają
przekazaniem. Klienci kolejnych serwisów: osobny plik `.refitter` w `Clients/<Serwis>/` i osobna rejestracja
`AddDownstreamApi<I…Api>(…, "<Serwis>").AddUserTokenForwarding()`.

## Kursy: zmiany kontraktu (2026-12-04)

Zestawienie zmian endpointów i treści wprowadzonych z kursami; kształty są w dokumencie OpenAPI, klienci BFF-ów są z niego
wygenerowani.

| Endpoint serwisu (BFF) | Zmiana |
|---|---|
| `POST /v1/editorial/contents` | `type` to `article`, `audio` albo `video`; `lesson` → 422 `validation_failed` (`type`, `invalid_value`) |
| `GET /v1/catalog/contents`, `GET /v1/catalog/search` (`…/materials/contents`, `…/materials/search`) | filtr `type=lesson` → 400 `invalid_parameter` |
| `PUT /v1/editorial/course-versions/{id}` | ciało ma wymagane `bodyMarkdown` (jak wersja materiału; limit ciała 2 MiB); odpowiedź ma `bodyMarkdown` z nadanymi identyfikatorami. Treść niepoprawna, wskazująca nieistniejący materiał albo pojęcie, z odnośnikiem `cite:` albo z blokiem `:::checklist` → 422 `validation_failed` (`errors[]` z linią albo polem `bodyMarkdown`) |
| `GET /v1/editorial/course-versions/{id}` | odpowiedź ma `bodyMarkdown`, `bodyJson`, `bodyText`, `bodyFormatVersion`, `bodySchemaVersion` (jak wersja materiału; `bodyJson` i `bodyText` są wyliczane przy odczycie) |
| `POST /v1/editorial/course-versions/{id}/transitions` (`publish`) | dodatkowe odmowy 409: `invalid_body`, `broken_reference` (`errors[]`), jak przy materiale |
| `GET /v1/catalog/courses/{courseId}` (`…/materials/courses/{courseId}`) | odpowiedź ma `bodySchemaVersion`, `body` (bloki), `terms`, `mediaCodes` obok `summary` i `modules`; ETag BFF-a liczy się z całej odpowiedzi |
| `GET /v1/catalog/search` (`…/materials/search`) | nowy parametr `kind` (`content` albo `course`; inna wartość → 400 `invalid_parameter`); pozycja ma `kind` oraz `content` albo `course` (podsumowanie kursu jak na liście kursów) i `snippet`. `type` zawęża do materiałów danego typu (kurs nie ma typu) |
| `GET /v1/catalog/search/suggest` (`…/materials/search/suggest`) | podpowiedź ma `kind` obok `id` i `title` |
| `GET /v1/catalog/sync` (`…/materials/sync`) | odpowiedź ma `changedCourses` (podsumowania kursów) i `removedCourses` (identyfikatory kursów) obok `changed` i `removed`; jeden `next` dla obu. Limit 500 zmian na odpowiedź liczy materiały i kursy razem |
| `GET /v1/editorial/review-due` | lista obejmuje opublikowane wersje kursów; pozycja ma `kind` (`content` albo `course`), `contentId` albo `courseId` (drugie `null`), `versionId`, `language`, `title`, `reviewDueAt` |
| `POST /v1/me/events` (`…/materials/me/events`) | nowe typy zdarzeń `course_favorite_added` i `course_favorite_removed` (wymagają `courseId`); odmowy: `unknown_course`, `not_in_experience`, brak `courseId` → `invalid_value` |
| `GET /v1/me/favorites` (`…/materials/me/favorites`) | pozycja ma `kind`; materiał: `content` i `state` (jak dotąd), kurs: `course` (podsumowanie kursu). Jedna lista od najnowszego dodania, jeden kursor |
| `GET /v1/me/courses/{courseId}/state` (`…/materials/me/courses/{courseId}/state`) | nowy endpoint, odpowiednik `GET /v1/me/contents/{contentId}/state`: `{ isFavorite }` dla kursu widocznego dla czytelnika (experience i język), także gdy czytelnik nie jest zapisany na kurs; kurs niewidoczny albo nieistniejący → 404 `not_found`. Zapis na kurs i postęp lekcji zostają w `GET /v1/me/courses/{courseId}` |
| `GET /v1/editorial/where-used` (`…/materials/editorial/where-used`) | lista obejmuje wersje kursów, których treść wskazuje szukany element (quiz, ćwiczenie, test, narzędzie, materiał, pojęcie albo plik); pozycja ma `kind` (`content` albo `course`), `contentId` albo `courseId` (drugie `null`), `versionId`, `language`, `state`, `placement` (dla kursu zawsze `body`). Kolejność: najpierw materiały, potem kursy, w każdej grupie po id, języku, numerze wersji i miejscu |
| `GET /v1/editorial/versions/{id}`, `GET /v1/catalog/contents/{contentId}` | bez zmiany kształtu; `bodyJson`/`body` i `bodyText` są wyliczane z markdownu przy odczycie (w bazie jest tylko markdown) |

Poza zakresem: kurs nie ma ocen.

## Materiał i kurs po id (2026-12-07)

Materiał i kurs nie mają już sluga; wskazuje je wyłącznie id, na brzegu API zwykły GUID (zapis z myślnikami, bez base62).

| Endpoint serwisu (BFF) | Zmiana |
|---|---|
| `GET /v1/catalog/contents/{contentId}`, `GET /v1/catalog/courses/{courseId}` (`…/materials/contents/{contentId}`, `…/materials/courses/{courseId}`) | w ścieżce id zamiast sluga; wartość, która nie jest GUID-em, nie pasuje do trasy (404) |
| `POST /v1/catalog/contents/batch` (`…/materials/contents/batch`) | ciało ma tylko `ids`; pola `slugs` nie ma |
| `POST /v1/editorial/contents` | ciało ma tylko `type`; odmowy `slug_taken` nie ma |
| `POST /v1/editorial/courses` | bez ciała; odmowy `slug_taken` nie ma |
| odpowiedzi z podsumowaniem, szczegółami, listą, wyszukiwaniem, podpowiedzią, „do przeglądu” i „gdzie użyto” | bez pola `slug`; podpowiedź ma `id` |
| `GET /v1/editorial/contents`, `GET /v1/editorial/courses` | `q` szuka w tytułach wersji |
| `PUT /v1/editorial/versions/{id}`, `PUT /v1/editorial/course-versions/{id}` | `content:<id>` i `:::content{code=<id>}` wskazują id materiału (GUID z myślnikami); inna wartość → 422 `validation_failed` (`invalid_code`, z linią), nieistniejący materiał → `unknown_content` |
| `GET /v1/catalog/references`, `GET /v1/editorial/where-used` | dla `kind=content` `code` to id materiału (GUID) |

## Rejestr mediów (2026-12-07)

Pliki trzyma osobny rejestr mediów; jego kontrakt, trasy BFF-ów dotyczące plików i sprawdzenia przy publikacji i
usuwaniu opisuje `docs/contracts/bff-media.md`. Zmiany po stronie serwisu materiałów:

| Endpoint serwisu (BFF) | Zmiana |
|---|---|
| `GET /v1/editorial/course-versions/{id}` (`…/materials/editorial/course-versions/{id}`) | odpowiedź ma `mediaCodes` (kody plików z treści, posortowane), jak szczegóły wersji materiału |
| `GET /v1/editorial/where-used?kind=media` (`…/materials/editorial/where-used`) | wersje wycofane nie są wymienione; dochodzą osoby, których zdjęciem jest plik: `kind: person`, `personCode`, `language`, a `versionId`, `state`, `placement`, `contentId`, `courseId` są `null`. Osoby są na końcu listy, po kodzie i języku |

Serwis materiałów nie ma już magazynu plików (sekcji `Storage`, SDK S3 ani sondy S3).

## Braki panelu redakcyjnego (2026-12-19)

| Endpoint serwisu (BFF) | Zmiana |
|---|---|
| `DELETE /v1/editorial/versions/{id}`, `DELETE /v1/editorial/course-versions/{id}` (`…/materials/editorial/versions/{id}`, `…/course-versions/{id}`) | nowe: porzucenie szkicu, 204, zakres `materials.content.write`; inny stan → 409 `version_not_editable`, szkic będący źródłem innej wersji → 409 `version_has_translation` |
| `POST /v1/editorial/versions/{id}/confirm-translation`, `POST /v1/editorial/course-versions/{id}/confirm-translation` (te same ścieżki w BFF) | nowe: redaktor potwierdza, że szkic tłumaczenia odpowiada obecnej wersji źródłowej; `sourceVersionId` wskazuje odtąd najnowszą wersję języka źródłowego, która była opublikowana, więc `isStale` znika. 204, zakres `materials.content.write`; nie szkic → 409 `version_not_editable`, nie tłumaczenie → 409 `not_translation` |
| `POST /v1/editorial/versions/{id}/transitions`, `POST /v1/editorial/course-versions/{id}/transitions` | nowa akcja `recall`: autor wycofuje prośbę o sprawdzenie, wersja wraca z `in_review` do `draft` (zakres zapisu; komentarz nieobowiązkowy, trafia do dziennika). Inny stan → 409 jak przy pozostałych akcjach |
| `POST /v1/editorial/versions/{id}/transitions`, `POST /v1/editorial/course-versions/{id}/transitions` | nowa akcja `comment`: uwaga w rozmowie o wersji. Stan się nie zmienia; w dzienniku obiegu powstaje wpis z `fromState` równym `toState`. Komentarz wymagany (pusty → 422), zakres zapisu albo recenzji, w każdym stanie wersji |
| `POST /v1/editorial/versions/{id}/transitions`, `POST /v1/editorial/course-versions/{id}/transitions` | nowe akcje `schedule` (z polem `publishAt`, termin w przyszłości; tylko wersja sprawdzona, zakres publikacji; zły termin → 422, zły stan → 409) i `unschedule`. Worker publikuje wersję po terminie w imieniu tego, kto zaplanował, z komentarzem `scheduled` w dzienniku; gdy publikacja jest niemożliwa, termin znika, a powód trafia do dziennika jako uwaga |
| `GET /v1/editorial/versions/{id}`, `GET /v1/editorial/course-versions/{id}` | nowe pola `publishAt` i `publishBy` (puste, gdy nikt nie zaplanował publikacji) |
| `GET /v1/editorial/contents`, `GET /v1/editorial/courses` | każda wersja na liście ma pole `publishAt` (puste, gdy nikt nie zaplanował publikacji) |
| `POST /v1/editorial/versions/{id}/duplicate` (ta sama ścieżka w BFF) | nowe: tworzy osobny materiał tego samego typu ze szkicem nr 1 w języku wskazanej wersji; treść i ustawienia skopiowane, tytuł z dopiskiem „ (kopia)”, bez wersji źródłowej. 201 `{contentId, versionId}`, `Location` szkicu, zakres `materials.content.write`; nieznana wersja → 404 |
| `GET /v1/editorial/contents`, `…/contents/counts`, `GET /v1/editorial/courses`, `…/courses/counts` (te same w BFF) | nowy parametr `mine=true`: tylko materiały i kursy, w których zalogowany redaktor zaczął wersję albo przesunął ją w obiegu (wpis w dzienniku obiegu z jego identyfikatorem) |
| `GET /v1/editorial/contents?deleted=true`, `POST /v1/editorial/contents/{id}/restore` (te same w BFF) | nowe: kosz materiałów. `deleted=true` zwraca usunięte materiały (z ich wersjami) zamiast żywych; `restore` wyjmuje materiał z kosza — 204, zakres `materials.content.delete`, materiału nie ma w koszu → 404. Wersje wycofane przy usunięciu zostają wycofane do ponownej publikacji |
| `POST /v1/editorial/contents/bin/purge`, `POST /v1/editorial/courses/bin/purge` (te same w BFF) | nowe: trwałe usuwanie z kosza. Treść `{ "ids": [..] }` usuwa wskazane pozycje z kosza, `{ "ids": null }` cały kosz; zakres `materials.content.delete`. Odpowiedź 200 `{ removed, kept, courses }`: materiał, który jest lekcją kursu (także kursu w koszu), zostaje — `kept` mówi ile, `courses` to tytuły tych kursów; dla kursów `kept` = 0. Dane czytelników i pliki mediów zostają |
| `GET /v1/editorial/courses?deleted=true`, `POST /v1/editorial/courses/{id}/restore` (te same w BFF) | nowe: kosz kursów, tak samo jak materiałów. `restore` — 204, zakres `materials.content.delete`, kursu nie ma w koszu → 404 |
| `POST /v1/editorial/course-versions/{id}/duplicate` (ta sama ścieżka w BFF) | nowe: tworzy osobny kurs ze szkicem nr 1 w języku wskazanej wersji; opis, ustawienia, moduły i lekcje skopiowane (lekcje wskazują te same materiały), tytuł z dopiskiem „ (kopia)”, bez wersji źródłowej. 201 `{courseId, versionId}`, `Location` szkicu, zakres `materials.content.write`; nieznana wersja → 404 |
| `GET /v1/editorial/contents/counts`, `GET /v1/editorial/courses/counts` (te same w BFF) | nowe pole `deleted`: ile materiałów albo kursów jest w koszu przy tych samych filtrach |
| `GET /v1/editorial/contents` (`…/materials/editorial/contents`) | nowe filtry `stale` i `reviewOverdue` (`true`) |
| `GET /v1/editorial/contents/counts` (`…/materials/editorial/contents/counts`) | nowe: `{ inReview, staleTranslations, reviewOverdue }`, liczby materiałów do liczników nad listą |
| `GET /v1/editorial/courses` (`…/materials/editorial/courses`) | wersja w pozycji ma też `experiences`, `reviewDueAt` i `isStale` |
| `GET /v1/editorial/where-used?kind=content` (`…/materials/editorial/where-used`) | wymienia też kursy, w których materiał jest lekcją (`placement: lesson`) |
| `GET /v1/editorial/where-used/media?codes=&codes=` (`…/materials/editorial/where-used/media`) | nowe: `{ items: [kod] }`, te z podanych plików (najwyżej 100), których coś używa |

## Nowy układ panelu redakcyjnego (2026-12-20)

| Endpoint serwisu (BFF) | Zmiana |
|---|---|
| `GET /v1/editorial/contents` (`…/materials/editorial/contents`) | nowe filtry `tag` i `todo` (`true`: materiały, które na kogoś czekają, `false`: pozostałe); `q` szuka też w temacie, streszczeniu i treści, także bez polskich liter |
| `GET /v1/editorial/courses` (`…/materials/editorial/courses`) | nowe filtry `experience` i `todo` |
| `GET /v1/editorial/where-used/media` (`…/materials/editorial/where-used/media`) | bez `codes` zwraca wszystkie używane pliki; `contentId` zawęża do jednego materiału |

## Listy panelu: zakładki, sortowanie, strony (2026-12-20)

| Endpoint serwisu (BFF) | Zmiana |
|---|---|
| `GET /v1/editorial/contents`, `GET /v1/editorial/courses` (`…/materials/editorial/contents`, `…/courses`) | nowy parametr `sort`: `updated` (ostatnio zmieniane, domyślnie), `updated_asc`, `title`, `title_desc`, `review` (najbliższy termin przeglądu opublikowanej wersji, pozycje bez terminu na końcu); inna wartość → 400 `invalid_parameter`. Tytuł do sortowania to tytuł najnowszej wersji polskiej, a gdy jej nie ma, pierwszego innego języka; porządek polski (`Polish_100_CI_AS`). Kursor pamięta sortowanie: użyty z innym → 400 `invalid_cursor` |
| `GET /v1/editorial/contents/counts` (`…/materials/editorial/contents/counts`) | przyjmuje te same filtry co lista (`language`, `type`, `experience`, `tag`, `stale`, `reviewOverdue`, `q`) i zwraca też liczby widoków: `all`, `todo`, `draft`, `approved`, `published`, `withdrawn` (obok `inReview`, `staleTranslations`, `reviewOverdue`) |
| `GET /v1/editorial/courses/counts` (`…/materials/editorial/courses/counts`) | nowe: `{ all, todo, draft, inReview, approved, published, withdrawn }` przy filtrach `language`, `experience`, `q` |

Stronicowanie zostaje na kursorze: lista nie zna numeru strony ani łącznej liczby, liczbę daje `counts`. Limit strony
jak dotąd najwyżej 50.

## Dokument OpenAPI

- Plik: `src/Services/Materials/Materials.Api/openapi/Materials.Api.json` (OpenAPI 3.0, jeden dokument serwisu). Tworzy go
  `Microsoft.AspNetCore.OpenApi` (dokumentacja XML kontrolerów i typów wchodzi do opisów).
- `operationId` = `{Kontroler}_{Akcja}` (bez sufiksu `Controller`), stabilne i unikalne — z nich powstają nazwy metod klienta.
- Schemat bezpieczeństwa `Bearer` (JWT) na każdej operacji; zapis wersji ma wymagany nagłówek `If-Match`, odczyt,
  utworzenie i zapis wersji zwracają nagłówek `ETag`.
- Odpowiedzi błędów: 400, 401, 403, 404, 422, 500 i 503 (`application/problem+json`) są zadeklarowane dla każdej
  operacji; akcje dodają tylko statusy z treścią biznesową (409, 413, 428).
- `required` w schematach: w odpowiedziach pole nullowalne nie jest wymagane (serwis pomija `null` w odpowiedziach
  czytelnika i w błędach); w żądaniach wymagane jest każde pole bez wartości domyślnej (parametr konstruktora rekordu) — jego brak odrzuca
  wiązanie (400 `bad_request`); takie pola są wymagane, ale nullowalne,
  żeby klient przekazał brak zamiast wartości domyślnej.
- Test `OpenApiDocumentTests` (`tests/Materials.IntegrationTests`) generuje dokument z hosta testowego i porównuje go z
  zatwierdzonym plikiem (końce linii bez znaczenia). Po zmianie API odświeżyć zatwierdzoną kopię (procedura w README,
  sekcja „OpenAPI i klienci BFF-ów”) i zatwierdzić zmieniony plik (różnica jest częścią przeglądu zmiany kontraktu).
