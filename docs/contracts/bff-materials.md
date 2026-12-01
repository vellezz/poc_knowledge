# Kontrakt BFF ↔ serwis materiałów

Obowiązuje od zadania R4 (plan `docs/superpowers/plans/2026-12-01-ddd-restructure-and-bff.md`, sekcja „Granica BFF ↔ serwis”).
Ten dokument opisuje zasady; **lista endpointów, parametrów, kształtów odpowiedzi i wymaganych zakresów jest wyłącznie
w dokumencie OpenAPI** `src/Materials/openapi/Materials.json` (generowanym przy budowaniu i zatwierdzanym w repozytorium).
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
  readiness = `/health/ready` (tylko SQL Server; broker i Meilisearch nie wpływają), monitoring = `/health` (SQL Server,
  Meilisearch, RabbitMQ przy `Events:Transport=rabbitmq`; niezdrowe lub zdegradowane → 503). Szczegóły: `docs/contracts/events.md`.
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
3. `/v1/me/…` bez `sub` → 401 `unauthorized`;
4. `experience` → 400 `invalid_experience`;
5. `language` (odczyty) → 400 `invalid_language`;
6. nieczytelna wartość innego parametru zapytania lub trasy (np. `limit=abc`, pusta liczba, powtórzona liczba) →
   400 `bad_request`;
7. `If-Match` przy zapisie wersji: brak → 428 `if_match_required`, nieczytelny → 400 `invalid_if_match`;
8. reguły przypadku użycia: 400 (`invalid_parameter`, `invalid_cursor`, …), 404 `not_found`, 409 (`invalid_transition`,
   `concurrency_conflict`, …), 403 `forbidden` z obiegu, 422 `validation_failed`;
9. 503 `retry_later` (ofiara zakleszczenia, `Retry-After: 1`), 503 `search_unavailable` (`Retry-After: 5`),
   500 `internal_error`.

Kolejność pilnują testy `tests/Materials.Tests/Integration/Http/ErrorPrecedenceTests.cs` i `BindingParityTests.cs`.

## Co musi dodać BFF

- **Stały `experience`** z konfiguracji BFF-a w każdym wywołaniu `/v1/catalog/…` i `/v1/me/…`.
- **Negocjację języka**: z `Accept-Language` klienta / ustawień użytkownika wybrać jeden kod ze słownika i podać jako
  `language`.
- **ETag / 304 / `Cache-Control` / `Vary`** odczytów czytelnika, liczone z odpowiedzi BFF-a (wcześniej robił to serwis:
  silny ETag z treści szczegółów materiału i kursu, 304 na pasujące `If-None-Match` także `W/"…"` i `*`,
  `Cache-Control: private, no-cache`, `Vary: Accept-Language, Authorization`).
- Przekazywanie tokenu użytkownika bez zmian, statusów i problemów serwisu bez zmian; 503/504 przy niedostępności i
  przekroczeniu czasu.

## Dokument OpenAPI

- Plik: `src/Materials/openapi/Materials.json` (OpenAPI 3.0, jeden dokument serwisu). Generuje go
  `Microsoft.AspNetCore.OpenApi` z `Microsoft.Extensions.ApiDescription.Server` przy każdym `dotnet build` projektu
  `src/Materials` (dokumentacja XML kontrolerów i typów wchodzi do opisów).
- `operationId` = `{Kontroler}_{Akcja}` (bez sufiksu `Controller`), stabilne i unikalne — z nich powstają nazwy metod klienta.
- Schemat bezpieczeństwa `Bearer` (JWT) na każdej operacji, wymagane zakresy w `x-required-scopes`; zapis wersji ma
  wymagany nagłówek `If-Match`, odczyt, utworzenie i zapis wersji zwracają nagłówek `ETag`.
- `required` w schematach mówi prawdę: pole nullowalne nie jest wymagane (serwis pomija `null` w odpowiedziach
  czytelnika i w błędach), a pola żądań, których brak serwis odrzuca, są wymagane i nienullowalne.
- Plik jest taki sam na każdym systemie (LF, opisy bez końców linii systemu).
- Każdy build zapisuje dokument do `src/Materials/obj/openapi/Materials.json`; test `OpenApiDocumentTests` nie przechodzi,
  gdy zatwierdzony plik różni się od niego bajt w bajt. Po zmianie API odświeżyć zatwierdzoną kopię:

  ```
  dotnet build src/Materials --no-incremental -p:UpdateOpenApiDocument=true
  ```

  i zatwierdzić zmieniony `src/Materials/openapi/Materials.json` (różnica pliku jest częścią przeglądu zmiany kontraktu).
