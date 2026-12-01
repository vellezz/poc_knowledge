# Serwis materiałów — przebudowa na DDD, czyste API domenowe i BFF-y

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task.

**Goal:** Przebudować gotowy serwis materiałów tak, żeby (1) był jednym projektem zorganizowanym według DDD, (2) wystawiał wyłącznie wewnętrzne API domenowe dla BFF-ów, (3) cała komunikacja z zewnątrz szła przez BFF-y dodane do tego repozytorium — bez zmiany zachowania domeny.

**Decyzje użytkownika (2026-12-01):** serwis domenowy odpowiada tylko za domenę; komunikacja z zewnątrz wyłącznie przez BFF; nie rozbijać materiałów na wiele projektów — **jeden projekt serwisu** plus `Materials.Contracts`; zastosować **DDD**; **BFF-y dodać do repozytorium**.

**Stan wyjściowy:** plan `2026-11-30-materials-domain.md`, zadania 1–12 zakończone (8 projektów, ok. 1070 testów, większość przez HTTP). Zadania 13 (magazyn plików) i 14 (transport MassTransit) z tamtego planu są przeniesione tutaj jako R5 i R7.

**Spec:** `docs/spec/materials-domain.md`. Decyzje D1–D20 z poprzedniego planu pozostają wiążące (konwencja nazw bazy, `datetime2` UTC, GUID-y base62, domyślne READ COMMITTED, brak Redisa, MediatR, MassTransit, xUnit).

## Global Constraints

- **Zachowanie domeny się nie zmienia.** Schemat bazy, nazwy tabel i kolumn, migracje (`InitialCatalog`, `InitialActivity`), kontrakty zdarzeń, kody błędów, reguły walidacji, gwarancje współbieżności i idempotencji pozostają takie same. Żadna asercja zachowania w istniejących testach nie jest osłabiana ani usuwana; testy wolno przenosić i dostosowywać do nowych ścieżek/tokenów (R4), nic więcej.
- **Jeden projekt serwisu:** `src/Materials` (host). Poza nim tylko `src/Materials.Contracts` (rekordy zdarzeń, bez zależności, do wydania jako pakiet) oraz BFF-y. Jeden projekt testów serwisu: `tests/Materials.Tests`.
- **Układ wewnątrz `Materials`:** konteksty `Catalog/` i `Activity/`, w każdym `Domain/`, `Application/`, `Infrastructure/`, `Api/`; wspólne rzeczy techniczne w `Shared/`; mapowanie między kontekstami w `ContextMap/`.
- **Reguły zależności (pilnowane testami architektury po przestrzeniach nazw, bo kompilator ich w jednym projekcie nie wymusi):**
  - `*.Domain` zależy tylko od BCL i `Materials.Shared.Domain` — zero EF Core, ASP.NET, MediatR, Meilisearch, MassTransit;
  - `*.Application` zależy od `Domain` własnego kontekstu, `Shared` i MediatR — nie od `Infrastructure` ani `Api` (dostęp do danych przez interfejsy repozytoriów z `Domain` i interfejsy zapytań z `Application`);
  - `*.Infrastructure` implementuje te interfejsy (EF, SQL, silnik wyszukiwania, broker);
  - `*.Api` zależy od `Application` (tylko `ISender` + mapowanie HTTP);
  - `Materials.Catalog.*` i `Materials.Activity.*` nie odwołują się do siebie nawzajem; jedynym miejscem, które zna oba, jest `Materials.ContextMap` (i `Program.cs`).
- **DDD taktycznie:** agregaty z zachowaniem i niezmiennikami (bez publicznych setterów), obiekty wartości, zdarzenia domenowe podnoszone przez agregaty i tłumaczone na zdarzenia integracyjne (`Materials.Contracts`) zapisywane do outboxa w tej samej transakcji, repozytoria per agregat, usługi domenowe tam, gdzie reguła obejmuje kilka agregatów. Strona odczytu (listy, szczegóły, wyszukiwanie, biblioteka użytkownika) to zapytania omijające agregaty (CQRS) — interfejsy w `Application`, SQL/EF w `Infrastructure`.
- **Współbieżność ma pierwszeństwo przed czystością wzorca.** Atomowe operacje (zajęcie wiersza warunkowym UPDATE, „tylko wyższa wartość”, przyrost czasu, przejście „raz” do ukończenia, blokada aplikacyjna dispatchera) zostają operacjami zbiorowymi w SQL — jako nazwane metody repozytoriów wyrażające intencję domenową. Reguła żyje w domenie (obiekt polityki, maszyna stanów), a repozytorium wykonuje ją atomowo. Wszystkie istniejące testy wyścigów muszą przechodzić.
- **Serwis nie rozmawia z klientami końcowymi.** Po R4 nie ma w nim tokenów użytkowników ani panelu, `Accept-Language`, ETag/304 ani kształtów ekranów — to rola BFF-ów.
- `TreatWarningsAsErrors`, `Nullable`, Central Package Management, zero ostrzeżeń, wynik testów bez szumu.

## Struktura docelowa

```
src/
  Materials/                          # jedyny projekt serwisu (host ASP.NET Core)
    Program.cs
    Catalog/
      Domain/          Contents/ (Content, ContentVersion, obiekty wartości, zdarzenia, IContentRepository …)
                       Courses/  Dictionaries/ (Tag, Person, Term, Experience, Language)
                       Workflow/ (stany, przejścia, role, reguły publikacji)
                       Markup/   (parser i model bloków — czysta domena)
      Application/     Editorial/ (komendy), Reading/ (zapytania + DTO), Search/ (port ISearchIndex, lematy)
      Infrastructure/  Persistence/ (CatalogDbContext, Configurations, Migrations, repozytoria, zapytania)
                       Search/ (Meilisearch, Morfologik)
      Api/             endpointy /catalog i /editorial
    Activity/
      Domain/          Progress/ (ContentProgress, CompletionPolicy), Courses/ (Enrollment),
                       Library/ (Favorite, Rating, ChecklistState), Events/ (ClientEvent i reguły przyjmowania)
      Application/     Ingest/, Completion/, Reading/, Privacy/
      Infrastructure/  Persistence/ (ActivityDbContext, Configurations, Migrations, repozytoria)
      Api/             endpointy /activity
    ContextMap/        CatalogFacts (adapter dla Aktywności), MyLibraryQueries (odczyty przekrojowe)
    Shared/
      Domain/          Entity, AggregateRoot, IDomainEvent, Result
      Outbox/  Messaging/  Persistence/  Paging/  Http/  Auth/
  Materials.Contracts/                # rekordy zdarzeń integracyjnych
  Bff.Experience/                     # BFF experience (jedno wdrożenie na experience, konfiguracja `Experience`)
  Bff.Admin/                          # BFF administracyjny — część dla panelu materiałów
tests/
  Materials.Tests/                    # Domain/ (bez bazy), Integration/ (przez HTTP, Testcontainers), Architecture/
  Bff.Tests/
```

## Granica BFF ↔ serwis (obowiązuje od R4)

| Sprawa | Serwis materiałów | BFF |
|---|---|---|
| Kto woła | tylko BFF-y i wywołania techniczne | aplikacja mobilna / panel |
| Uwierzytelnienie | token usługi (JWT, client credentials) z `scope`: `materials.catalog.read`, `materials.editorial`, `materials.activity`, `materials.internal` | token użytkownika końcowego / konta panelu |
| Experience | claim `experience` w tokenie usługi BFF-a experience (specyfikacja: „kontekst przekazywany w tokenie między serwisami”) — BFF nie może poprosić o cudze | z własnej konfiguracji wdrożenia |
| Język | jawny parametr `language` (kod ze słownika) | ustala z ustawień użytkownika / `Accept-Language` |
| Użytkownik | jawnie w ścieżce `/activity/users/{userId}/…` (zaufany wywołujący) | z tokenu użytkownika (`sub`) |
| Aktor redakcyjny | nagłówki `X-Actor-Id`, `X-Actor-Role` (`author\|reviewer\|editor\|operator`) — rola jest wejściem reguł obiegu | z tokenu konta panelu |
| ETag / 304, `Cache-Control`, `Vary` | brak | BFF liczy z własnej odpowiedzi |
| Kształt odpowiedzi | zasoby domenowe | ekrany; składanie z innymi serwisami (rejestr mediów, testy, ćwiczenia — gdy powstaną) |
| Błędy | `problem+json` z `code` | mapuje na kontrakt klienta (przekazuje `code`) |

Ścieżki serwisu: `/catalog/…` (listy, szczegóły, batch, kursy, references, sync, offline, search, suggest), `/editorial/…` (materiały, wersje, obieg, kursy, słowniki, where-used, reindex), `/activity/users/{userId}/…` (events, favorites, history, continue, contents/{id}/state, courses; `DELETE /activity/users/{userId}` = usunięcie danych, scope `materials.internal`).

---

### Task R1: Jeden projekt — konsolidacja mechaniczna

Przenieść kod z 8 projektów do `src/Materials` w układzie docelowym na poziomie kontekst/warstwa (pliki trafiają do właściwych folderów i przestrzeni nazw; logika bez zmian), `Materials.Contracts` zostaje. Testy z `Materials.Markup.Tests` i `Materials.IntegrationTests` do `tests/Materials.Tests`. Stare projekty usunąć z rozwiązania i z dysku. Zastąpić test referencji projektów testami architektury po przestrzeniach nazw (reguły z Global Constraints; w R1 włączone: Catalog ↔ Activity, Markup bez EF/ASP.NET; pozostałe reguły dodane jako testy oznaczone do włączenia w R2/R3 z listą bieżących naruszeń — nie `Skip` bez listy).

- Migracje: klasy migracji i snapshoty przenoszą się razem z kontekstami; identyfikatory migracji i nazwy tabel historii bez zmian; `dotnet ef migrations has-pending-model-changes` dla obu kontekstów — brak zmian; migracja na czystej bazie daje identyczny schemat (test porównujący `INFORMATION_SCHEMA` przed/po nie jest wymagany, wystarczy brak zmian modelu + zielone testy schematu).
- `docker-compose.yml`, `global.json`, CPM bez zmian merytorycznych.
- **Akceptacja:** `dotnet build` 0 ostrzeżeń; pełny zestaw testów zielony z tą samą liczbą testów co przed (podać liczby przed/po); żadnej zmiany w treści asercji (diff testów = przeniesienia, przestrzenie nazw, `using`).
- Commit: `refactor: single Materials project with context/layer layout`.

### Task R2: Katalog — model domenowy

Wprowadzić DDD w kontekście Katalogu bez zmiany zachowania.

- **Agregaty:** `Content` (tożsamość, slug, typ, miękkie usunięcie), `ContentVersion` (metadane, treść i pochodne, kolekcje: experience, tagi, osoby, źródła, „co dalej”, odwołania, media; stan obiegu), `Course`, `CourseVersion` (moduły, lekcje); encje słownikowe `Tag`, `Person`, `Term`, `Experience`, `Language`.
- **Obiekty wartości (konwertery EF, kolumny bez zmian):** `Slug`, `LanguageCode`, `DictionaryCode`, `ExternalId` (GUID + base62), `VersionNo`, `CompletionRule` (procent, minimalny czas, wymagane quizy), `Body` (markdown + json + tekst + wersje formatu), `ActorRole`.
- **Zachowanie w agregatach:** `ContentVersion.Revise(…)` (zapis szkicu: przyjmuje wynik `MarkupProcessor` i zweryfikowane odwołania, przelicza spis odwołań i mediów), `Submit/Approve/Reject/SendBack/Publish/Withdraw` z tabelą przejść i rolami jako regułą domenową; reguły publikacji jako specyfikacje (`experience_required`, `completion_condition_required`, `broken_reference`, kursy: `lessons_required`, `lesson_not_published`); `Content.Delete()` z regułami blokady. Agregaty podnoszą zdarzenia domenowe (`ContentVersionPublished`, `ContentVersionWithdrawn`, …).
- **Usługi domenowe:** publikacja z zastąpieniem poprzedniej wersji (obejmuje dwa agregaty), kontrola „jedna otwarta wersja”, `isStale`.
- **Repozytoria** (`IContentRepository`, `IContentVersionRepository`, `ICourseRepository`, …) w `Domain`, implementacje EF w `Infrastructure`; operacje atomowe (zajęcie wersji po `RowVersion`/stanie, blokada rodzica, kolejność blokad rodzic → wersja) jako metody repozytoriów. Jednostka pracy zapisuje agregaty i w tej samej transakcji tłumaczy zdarzenia domenowe na `Materials.Contracts` w outboxie (jeden tłumacz w `Application`).
- **Application:** komendy redakcyjne używają repozytoriów i agregatów; zapytania (listy panelu, szczegóły wersji, workflow-log, review-due, compare, where-used, cały odczyt czytelnika, sync, wyszukiwanie) pozostają zapytaniami — interfejsy w `Application`, implementacje w `Infrastructure`.
- **Testy:** nowe szybkie testy domenowe w `tests/Materials.Tests/Domain/Catalog` (maszyna stanów z macierzą ról, reguły publikacji, `CompletionRule`, obiekty wartości, przeliczanie odwołań) — bez bazy; wszystkie istniejące testy integracyjne zielone bez zmiany asercji; włączyć testy architektury dla `Catalog.Domain` i `Catalog.Application`.
- Zadanie jest duże — wykonawca może je zrealizować kilkoma commitami (wersje+obieg, kursy, słowniki, odczyt), każdy z zielonym zestawem testów.
- Commit(y): `refactor(catalog): domain model, repositories, domain events`.

### Task R3: Aktywność — model domenowy

- **Agregaty:** `ContentProgress` (stan użytkownik+materiał z pozycjami per język), `Enrollment`, `Favorite`, `Rating`, `ChecklistState`, `QuizCompletion`; **obiekty wartości:** `UserId`, `ProgressPercent`, `Position`, `Rating`, `CompletionPolicy` (z `VersionFacts`: próg czytania istnieje tylko przy ustawionym procencie; wymagane quizy „wszystkie”) z metodą `IsSatisfiedBy(progress, completedQuizzes)`; `ClientEvent` jako polimorficzny model zdarzeń klienta z regułami walidacji w domenie (dzisiejsze applier-y: reguły do `Domain`, orkiestracja do `Application`).
- **Repozytoria** z atomowymi operacjami intencyjnymi: `RecordProgressAsync` (maksimum/suma w SQL), `TryCompleteAsync(policy)` (warunkowy UPDATE; wynik „przeszło teraz / już było”), `LockOpenEnrollmentsAsync`, `TryCompleteEnrollmentAsync`, idempotencja przez `ProcessedClientEvent`. Reguła ukończenia istnieje raz w `CompletionPolicy`; repozytorium dostaje jej parametry — test jednostkowy polityki + istniejące testy integracyjne pilnują zgodności SQL z polityką (dodać test parametryzowany porównujący wynik polityki w pamięci z wynikiem warunkowego UPDATE dla tej samej macierzy przypadków).
- Port `ICatalogFacts` zostaje w `Activity.Application`, implementacja w `ContextMap`.
- **Testy:** domenowe (`CompletionPolicy`, walidacja zdarzeń, przycinanie czasu klienta, reguły „nie cofaj”), istniejące integracyjne i wyścigowe zielone bez zmiany asercji; włączyć testy architektury dla `Activity.*`.
- Commit(y): `refactor(activity): domain model and intent repositories`.

### Task R4: Czyste API domenowe serwisu

- Nowe ścieżki i uwierzytelnienie według sekcji „Granica BFF ↔ serwis”. Usunąć z serwisu: polityki oparte na rolach panelu i tokenach użytkowników, parsowanie `Accept-Language`, ETag/304/`Cache-Control`/`Vary`, ścieżki `/v1/*`, `/admin/*`, `/internal/*`.
- Polityki: po jednej na `scope`; `/catalog/*` wymaga dodatkowo claimu `experience`; `/editorial/*` wymaga nagłówków aktora (brak lub nieznana rola → 400 `invalid_actor`); reguły ról przejść i operacji (D5) pozostają regułami domeny, a zła rola nadal daje 403 `forbidden`.
- `language` jako wymagany parametr zapytania w `/catalog/*` i w odczytach `/activity/users/{userId}/*` (brak/nieznany → 400 `invalid_language`).
- Testy integracyjne serwisu przepiąć na nowe ścieżki i tokeny usług przez warstwę pomocniczą testów (asercje zachowania bez zmian); testy ETag/304 i `Accept-Language` przenieść do R6 (BFF) — w R4 zastąpić je testami parametru `language`; wynik: lista usuniętych/przeniesionych testów w raporcie.
- Dokument `docs/contracts/bff-materials.md`: pełna lista endpointów serwisu z parametrami, scope'ami, kodami błędów oraz obowiązkami BFF-a.
- Commit: `refactor(api): internal domain API for BFFs`.

### Task R5: Transport zdarzeń — MassTransit na RabbitMQ

Zadanie 14 poprzedniego planu, w nowym układzie (`Shared/Messaging`): `MassTransitEventTransport : IEventTransport` (publikacja z `MessageId` = id wiersza outboxa, timeout publikacji), konsument `QuizCompleted` (kontrakt D17 z `Guid QuizId`) wołający komendę Aktywności, ponowienia i kolejka `_error`, wybór transportu `Events:Transport = none|rabbitmq`, health check (SQL, RabbitMQ, Meilisearch). Testy z kontenerem RabbitMQ jak w tamtym planie (dostarczenie, broker niedostępny → wiadomość zostaje w outboxie, duplikat `QuizCompleted` nie daje drugiego `ContentCompleted`, wadliwa wiadomość → `_error`).
- Commit: `feat(messaging): masstransit event transport and quiz consumer`.

### Task R6: BFF-y

- **`Bff.Experience`** (wdrażany osobno dla każdego experience; konfiguracja `Bff:Experience`): waliduje token użytkownika końcowego (JWT; konfiguracja `Auth:*`), pozyskuje token usługi z claimem `experience` (klient OAuth client-credentials za interfejsem `IServiceTokenProvider`; w testach i lokalnie dostawca podpisujący kluczem symetrycznym z konfiguracji), woła serwis typowanym `HttpClient` z odpornością (timeout, ponowienie idempotentnych odczytów, 503 `retry_later` przekazywane z `Retry-After`). Endpointy dla aplikacji: `/v1/contents`, `/v1/contents/{slug}` (ETag/304, `Cache-Control: private, no-cache`, `Vary`), `/v1/contents/batch`, `/v1/courses`, `/v1/courses/{slug}`, `/v1/search`, `/v1/search/suggest`, `/v1/sync`, `/v1/contents/{slug}/offline`, `/v1/references`, `/v1/me/events`, `/v1/me/favorites|history|continue`, `/v1/me/contents/{id}/state`, `/v1/me/courses[/{id}]`. Język: jeden kod z `Accept-Language` (ścisłe reguły jak dotąd). Użytkownik: `sub`.
- **`Bff.Admin`** (część materiałowa globalnego BFF administracyjnego): waliduje token konta panelu (role `author|reviewer|editor|operator`), przekazuje aktora nagłówkami, endpointy `/admin/materials/…` odwzorowujące `/editorial/…`.
- Składanie z rejestrem mediów oraz serwisami testów i ćwiczeń nie jest budowane (serwisy nie istnieją; specyfikacja każe działać bez nich) — BFF przekazuje identyfikatory, a miejsce rozszerzenia opisuje `docs/contracts/bff-materials.md`. Bez atrap w kodzie.
- **Testy (`tests/Bff.Tests`):** BFF + serwis w jednym procesie testowym (dwa `WebApplicationFactory`, serwis na Testcontainers jak dotąd): przeniesione testy ETag/304 i `Accept-Language`; izolacja experience (BFF `mental` nie zobaczy treści `fizjo`); `sub` → `userId`; rola z tokenu panelu → reguły obiegu (403); przekazanie `code` błędu; token użytkownika wysłany wprost do serwisu jest odrzucany (401/403); serwis niedostępny → 503.
- README dla całego repozytorium (uruchomienie, konfiguracja, zasady wdrażania zdarzeń, kontrakt usunięcia danych po zablokowaniu konta, decyzje).
- Commit(y): `feat(bff): experience and admin BFFs`.

### Task R7: Magazyn plików (do potwierdzenia przed startem)

Zadanie 13 poprzedniego planu (`IMediaStorage` + S3) było biblioteką dla rejestru mediów, którego serwis materiałów nie używa. W układzie jednoprojektowym byłby to kod niewołany przez nikogo. Przed startem potwierdzić z użytkownikiem: (a) pominąć do czasu powstania rejestru mediów, (b) dodać jako `Shared/Storage` mimo braku użycia, (c) osobne repozytorium/projekt rejestru.

## Review Focus

1. **Regresje ukryte w refaktorze współbieżności:** kolejność blokad rodzic → wersja, zajęcia warunkowym UPDATE, „raz” dla zdarzeń ukończenia, blokada aplikacyjna dispatchera — po R2/R3 każdy test wyścigów musi nadal ćwiczyć tę samą ścieżkę bazy (nie tylko przechodzić).
2. **Wycieki po zmianie granicy:** po R4 experience pochodzi wyłącznie z tokenu usługi, użytkownik wyłącznie ze ścieżki zaufanego wywołującego; token użytkownika wysłany do serwisu jest odrzucany; BFF nie pozwala klientowi podać cudzego `userId`, experience ani roli.
3. **Domena naprawdę czysta:** żadnych typów EF/ASP.NET w `*.Domain`; agregaty nie mają publicznych setterów obchodzących niezmienniki; reguła nie jest zdublowana w handlerze i w agregacie.
4. **Migracje nietknięte:** brak oczekujących zmian modelu w obu kontekstach po każdym zadaniu; nazwy obiektów bazy bez zmian (test konwencji nazw zielony).
5. **Brak zmiany zachowania:** liczba testów nie maleje bez wyjaśnienia; każda zmieniona asercja opisana w raporcie zadania.
