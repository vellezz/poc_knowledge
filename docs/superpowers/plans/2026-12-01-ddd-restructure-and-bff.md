# Serwis materiałów — przebudowa na DDD, czyste API domenowe i BFF-y

> **Zastąpiony przez** `2026-12-02-template-alignment.md` (niedokończone etapy R6b, R7 i D przejął tamten plan). Zostaje jako
> historia: jeden projekt serwisu, `Bff.Experience.Shared` i własny outbox opisane niżej już nie istnieją. Aktualny stan
> opisuje `README.md` i `docs/contracts/`.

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
- **Serwis nie rozmawia z klientami końcowymi.** Woła go tylko BFF, który przekazuje token użytkownika; po R4 nie ma w serwisie `Accept-Language`, ETag/304 odczytów ani kształtów ekranów — to rola BFF-ów.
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
  Bff.Mental/                         # BFF experience mental (każde experience ma własny BFF)
  Bff.Fizjo/                          # BFF experience fizjo (ten sam wzór, inna stała experience)
  Bff.Experience.Shared/              # wspólny kod BFF-ów experience (klient Refit, ETag, język, przekazywanie błędów)
  Bff.Admin/                          # BFF administracyjny — część dla panelu materiałów
tests/
  Materials.Tests/                    # Domain/ (bez bazy), Integration/ (przez HTTP, Testcontainers), Architecture/
  Bff.Tests/
```

## Granica BFF ↔ serwis (obowiązuje od R4)

Decyzje użytkownika z 2026-12-01 po analizie szablonu organizacji (`.superpowers/reference/template-digest.md`; szablon jest wzorem podejścia, nie kodem do skopiowania):

| Sprawa | Serwis materiałów | BFF |
|---|---|---|
| Kto woła | tylko BFF-y (izolacja sieciowa po stronie wdrożenia) | aplikacja mobilna / panel |
| Tożsamość | **token użytkownika przekazany przez BFF bez zmian**; serwis sam waliduje JWT i bierze użytkownika wyłącznie z `sub`; nigdy nie ufa identyfikatorowi użytkownika z treści, ścieżki ani nagłówków | waliduje token użytkownika i przekazuje go dalej |
| Uprawnienia | **zakresy (scope) z CIAM, nie role**: `materials.catalog.read`, `materials.activity` (czytelnik); `materials.content.read`, `materials.content.write`, `materials.content.review`, `materials.content.publish`, `materials.content.delete`, `materials.dictionaries.write` (redakcja) | może sprawdzić wcześniej dla wygody, ale rozstrzyga serwis |
| Experience | **jawny parametr żądania** (`experience`, kod ze słownika) — filtr treści, nie granica bezpieczeństwa | każdy experience ma własny BFF, który zawsze podaje swój kod (stała w konfiguracji BFF-a); klient nie może go zmienić |
| Język | jawny parametr `language` (kod ze słownika) | ustala z `Accept-Language` / ustawień użytkownika |
| ETag / 304, `Cache-Control`, `Vary` | brak dla odczytów czytelnika; `If-Match` z wersją wiersza przy zapisie redakcyjnym zostaje (ochrona przed równoczesną edycją to reguła domeny) | BFF liczy ETag z własnej odpowiedzi |
| Styl API | **kontrolery MVC**, zatwierdzony w repozytorium dokument OpenAPI (`src/Materials/openapi/Materials.json`, generowany przy budowaniu), stronicowanie kursorem, `problem+json` z obecnymi kodami `code` (format kodów bez zmian) | woła serwis **klientem Refit generowanym z OpenAPI** (Refitter); przekazuje status i `problem+json` serwisu bez zmian; serwis niedostępny → 503, timeout → 504 |
| Usuwanie danych użytkownika (RODO) | **usunięte z zakresu** — działanie administracyjne do opracowania później; endpoint i kod usuwania znikają | — |

Mapowanie dotychczasowych ról (D5) na zakresy: autor = `content.read` + `content.write`; recenzent = `content.read` + `content.review`; redaktor = autor + `content.publish` + `dictionaries.write`; operator = redaktor + `content.review` + `content.delete`. Reguły obiegu w domenie operują na uprawnieniach (zapis i wysłanie do recenzji wymaga `write`, zatwierdzenie i odrzucenie `review`, publikacja, wycofanie i cofnięcie do szkicu `publish`, usunięcie `delete`); brak uprawnienia → 403 `forbidden`.

Ścieżki serwisu (wersjonowane, `/v1/…`): `/v1/catalog/…` (listy, szczegóły, batch, kursy, references, sync, offline, search, suggest — wymagają `experience` i `language`), `/v1/editorial/…` (materiały, wersje, obieg, kursy, słowniki, where-used, reindex), `/v1/me/…` (events, favorites, history, continue, contents/{id}/state, courses — użytkownik z `sub`; odczyty wymagają `experience` i `language`, zapis zdarzeń `experience`).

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

- Kontrolery MVC w `*/Api` zamiast minimal API; ścieżki, tożsamość, zakresy, parametry `experience`/`language` według sekcji „Granica BFF ↔ serwis”. Kontrolery są cienkie (`ISender` + mapowanie wyniku); publiczne typy API mają dokumentację XML (z niej powstaje OpenAPI).
- Uwierzytelnienie: JWT użytkownika (konfiguracja `Auth:Authority`/`Auth:Audiences`; w testach klucz symetryczny jak dotąd), użytkownik z `sub`, autoryzacja po zakresach (claim `scope`, wartości rozdzielone spacją). Usunąć: role panelu, claim `experience`, zakres `materials.internal`, parsowanie `Accept-Language`, ETag/304/`Cache-Control`/`Vary` odczytów, endpoint i kod usuwania danych użytkownika (`UserDataEraser` i jego testy — decyzja użytkownika), ścieżki `/admin/*` i `/internal/*`.
- `experience`: wymagany parametr zapytania w `/v1/catalog/*` i `/v1/me/*` (kod ze słownika; brak/nieznany → 400 `invalid_experience`); `language`: wymagany parametr w odczytach (brak/nieznany → 400 `invalid_language`). Reguła widoczności bez zmian — zmienia się tylko źródło wartości.
- Reguły obiegu przechodzą z ról na uprawnienia (zakresy) zgodnie z mapowaniem; macierz „kto może co” w testach zostaje ta sama po przełożeniu ról na zestawy zakresów.
- OpenAPI: dokument generowany przy budowaniu i zatwierdzony w repozytorium (`src/Materials/openapi/Materials.json`); test, który nie przechodzi, gdy zatwierdzony dokument różni się od wygenerowanego.
- Testy integracyjne przepiąć przez warstwę pomocniczą testów (ścieżki, tokeny z zakresami, parametry); asercje zachowania bez zmian. Testy ETag/304 i `Accept-Language` przenieść do R6 (BFF). Testy usuwania danych usunąć razem z funkcją. Raport: lista przeniesionych/usuniętych testów.
- Dokument `docs/contracts/bff-materials.md`: obowiązki BFF-a i serwisu, zakresy, parametry, kody błędów (lista endpointów wynika z OpenAPI).
- Commit(y): `refactor(api): controllers, user-token auth with scopes, explicit experience and language`.

### Task R5: Transport zdarzeń — MassTransit na RabbitMQ

Zadanie 14 poprzedniego planu, w nowym układzie (`Shared/Messaging`): `MassTransitEventTransport : IEventTransport` (publikacja z `MessageId` = id wiersza outboxa, timeout publikacji), konsument `QuizCompleted` (kontrakt D17 z `Guid QuizId`) wołający komendę Aktywności, ponowienia i kolejka `_error`, wybór transportu `Events:Transport = none|rabbitmq`, health check (SQL, RabbitMQ, Meilisearch). Testy z kontenerem RabbitMQ jak w tamtym planie (dostarczenie, broker niedostępny → wiadomość zostaje w outboxie, duplikat `QuizCompleted` nie daje drugiego `ContentCompleted`, wadliwa wiadomość → `_error`).
- Commit: `feat(messaging): masstransit event transport and quiz consumer`.

### Task R6: BFF-y

Każde experience ma własny BFF. W repozytorium powstają: **`src/Bff.Mental`** (BFF experience `mental` — wzorcowy), **`src/Bff.Fizjo`** (ten sam wzór ze stałą experience `fizjo` — decyzja użytkownika z 2026-12-01; wspólny kod obu BFF-ów experience nie jest kopiowany: trafia do jednej współdzielonej biblioteki `src/Bff.Experience.Shared`, a hosty różnią się konfiguracją) oraz **`src/Bff.Admin`** (część materiałowa BFF-a administracyjnego).

- BFF jest bezstanowym hostem MVC bez bazy i bez referencji do projektu serwisu ani `Materials.Contracts`. Woła serwis **klientem Refit wygenerowanym Refitterem** z zatwierdzonego `src/Materials/openapi/Materials.json` (`Clients/Materials/materials.refitter`, wynik w `Generated/`), z przekazywaniem tokenu użytkownika i standardową odpornością (timeout; ponowienia tylko GET/HEAD).
- `Bff.Mental`: waliduje token użytkownika (własne audience), zawsze dokłada `experience=mental` (stała z konfiguracji; klient nie może jej nadpisać), język z jednego kodu w `Accept-Language` (ścisłe reguły jak dotąd w serwisie), ETag/304 + `Cache-Control: private, no-cache` + `Vary` dla szczegółów materiału i kursu. Endpointy `/v1/materials/…` odwzorowujące `/v1/catalog/…` i `/v1/me/…` serwisu; odpowiedzi i `problem+json` serwisu przekazywane bez zmian; serwis niedostępny → 503 `downstream.unavailable`, timeout → 504 `downstream.timeout`.
- `Bff.Admin`: waliduje token konta panelu, przekazuje go dalej; endpointy `/v1/materials/…` odwzorowujące `/v1/editorial/…` (w tym `If-Match`).
- Składanie z rejestrem mediów oraz serwisami testów i ćwiczeń nie jest budowane (nie istnieją; specyfikacja każe działać bez nich) — BFF przekazuje identyfikatory; miejsce rozszerzenia opisuje `docs/contracts/bff-materials.md`. Bez atrap.
- **Testy (`tests/Bff.Tests`):** BFF + serwis w jednym procesie testowym (serwis na Testcontainers jak dotąd): przeniesione testy ETag/304 i `Accept-Language`; klient nie może podać cudzego experience (parametr z żądania klienta jest odrzucany lub ignorowany) — BFF `mental` nie zobaczy treści `fizjo`; token użytkownika dociera do serwisu i `sub` wyznacza użytkownika; zakresy konta panelu → reguły obiegu (403 przekazane); `code` błędu przekazany bez zmian; serwis niedostępny → 503; test zgodności wygenerowanego klienta z bieżącym OpenAPI.
- README dla całego repozytorium (uruchomienie, konfiguracja, zasady wdrażania zdarzeń, decyzje D1–D20 i decyzje z 2026-12-01).
- Commit(y): `feat(bff): mental and admin BFFs`.

### Task R7: Magazyn plików w infrastrukturze (SeaweedFS)

Decyzja użytkownika z 2026-12-01: magazyn dołączyć, w ramach infrastruktury, na SeaweedFS (zgodny z API S3; użytkownik napisał „sweepfs” — przyjęto SeaweedFS).

- Port `IMediaStorage` (nazwy i operacje z zadania 13 poprzedniego planu oraz ze specyfikacji) w `Materials.Shared` bez zależności od SDK; implementacja S3 w `Materials.Shared.Infrastructure.Storage` na `AWSSDK.S3` skonfigurowanym pod SeaweedFS: `Storage:ServiceUrl`, `Storage:Bucket`, `Storage:AccessKey`/`Storage:SecretKey`, `ForcePathStyle = true`, bez założeń specyficznych dla AWS (regiony, ACL, funkcje nieobsługiwane przez SeaweedFS).
- Rejestracja w DI i kontrola stanu (`/health/ready`) magazynu; brak konfiguracji = magazyn wyłączony, serwis startuje (materiały nadal przechowują tylko identyfikatory mediów).
- Testy integracyjne na kontenerze SeaweedFS (Testcontainers, obraz `chrislusf/seaweedfs` z bramką S3): zapis, odczyt, usunięcie, adres podpisany, brak obiektu, limit rozmiaru — zgodnie z tym, co definiuje specyfikacja.
- Reguła architektury: typy `Amazon.*` tylko w `Shared.Infrastructure.Storage`.
- Commit(y): `feat(storage): media storage on SeaweedFS (S3 API)`.

## Review Focus

1. **Regresje ukryte w refaktorze współbieżności:** kolejność blokad rodzic → wersja, zajęcia warunkowym UPDATE, „raz” dla zdarzeń ukończenia, blokada aplikacyjna dispatchera — po R2/R3 każdy test wyścigów musi nadal ćwiczyć tę samą ścieżkę bazy (nie tylko przechodzić).
2. **Wycieki po zmianie granicy:** po R4 experience pochodzi wyłącznie z tokenu usługi, użytkownik wyłącznie ze ścieżki zaufanego wywołującego; token użytkownika wysłany do serwisu jest odrzucany; BFF nie pozwala klientowi podać cudzego `userId`, experience ani roli.
3. **Domena naprawdę czysta:** żadnych typów EF/ASP.NET w `*.Domain`; agregaty nie mają publicznych setterów obchodzących niezmienniki; reguła nie jest zdublowana w handlerze i w agregacie.
4. **Migracje nietknięte:** brak oczekujących zmian modelu w obu kontekstach po każdym zadaniu; nazwy obiektów bazy bez zmian (test konwencji nazw zielony).
5. **Brak zmiany zachowania:** liczba testów nie maleje bez wyjaśnienia; każda zmieniona asercja opisana w raporcie zadania.

---

## Etap D: model domenowy od domeny, nie od starych procedur (po R6/R7)

Uwaga użytkownika z 2026-12-01: „nie widzę tu DDD”. Diagnoza: R2/R3 dołożyły agregaty, obiekty wartości i zdarzenia, ale pod warunkiem „zero zmian zachowania i ta sama ścieżka SQL”. W efekcie handlery nadal są procedurami (otwierają transakcje, zajmują wiersze, łapią konflikty), obieg jest jednym ogólnym „przejdź do stanu X”, część reguł żyje w warstwie aplikacji albo w SQL, a agregat postępu nie ma stanu w pamięci. Etap D odwraca priorytet: **najpierw model, potem mechanika**.

Zasady etapu D (zastępują w `ddd-conventions.md` regułę „współbieżność ma pierwszeństwo przed czystością wzorca” oraz „testy ścieżki SQL są specyfikacją”):

- **Handler komendy = wczytaj agregat → wywołaj metodę w języku domeny → koniec.** Transakcja, zapis, outbox i zamiana konfliktu współbieżności na błąd są w zachowaniach potoku MediatR (`TransactionBehavior`), nie w handlerach. Żadnych `BeginTransaction`, „claimów”, `try/catch` w handlerach.
- **Komendy i metody nazwane intencją:** `SubmitForReview`, `Approve`, `Reject`, `Publish`, `Withdraw`, `SendBackToDraft`, `Revise`, `Delete` — zamiast jednego `Transition(to)`. Endpointy redakcyjne odpowiadają tym intencjom (`POST …/versions/{id}/publish` itd.); OpenAPI i klient BFF-ów są regenerowane.
- **Współbieżność: optymistyczna.** `rowversion` na korzeniu agregatu + unikalne indeksy jako ostateczny arbiter (np. „jedna opublikowana wersja na język” już jest indeksem). Przegrany wyścig = konflikt (409) albo ponowienie komendy w zachowaniu potoku. Jawna blokada zostaje tylko tam, gdzie niezmiennik obejmuje kilka agregatów i nie da się go wyrazić ograniczeniem — każdy taki przypadek opisany i uzasadniony w kodzie. Domyślny poziom izolacji READ COMMITTED bez zmian.
- **Reguły w domenie:** sprawdzenie odwołań przy publikacji, zastąpienie poprzedniej opublikowanej wersji, „jedna otwarta wersja na materiał i język” — jako metody agregatów albo usługi domenowe z portami w domenie; warstwa aplikacji nie zawiera reguł (znika m.in. odtwarzanie komendy zapisu z zapisanej wersji).
- **Aktywność:** `ContentProgress`, zapis na kurs, ocena, lista kontrolna wczytują stan, zmieniają go w pamięci (`Merge`, polityka ukończenia) i zapisują z kontrolą `rowversion`; koniec z regułami wykonywanymi wyłącznie w SQL. Idempotencja zdarzeń klienta (znacznik przetworzonego zdarzenia) zostaje.
- **Żądania HTTP oddzielone od komend:** kontroler mapuje DTO żądania na komendę; znacznik pól wymaganych wraca do warstwy API.
- **Strona odczytu bez zmian** (zapytania na modelach odczytu) — to jest zgodne ze wzorcem organizacji.
- **Testy:** testy zachowania przez HTTP zostają. Testy przywiązane do mechaniki (liczenie poleceń SQL, bramki na konkretnej instrukcji) są zastępowane testami niezmienników pod współbieżnością: N równoległych komend → dokładnie jeden zwycięzca, poprawny stan końcowy, dokładnie jedno zdarzenie.

### Task D1: Pilot — publikacja materiału od końca do końca

Zachowania potoku (`TransactionBehavior` z outboxem i ponowieniem przy konflikcie), a na nich jedna pełna ścieżka: `ContentVersion` z metodami intencji i komendami `SubmitForReview`/`Approve`/`Reject`/`Publish`/`Withdraw`/`SendBackToDraft`, usługa domenowa publikacji (zastąpienie poprzedniej wersji, sprawdzenie odwołań), współbieżność optymistyczna, endpointy intencji, testy niezmienników pod współbieżnością. **Po D1 pokazać użytkownikowi kod jednej komendy przed rozlaniem wzorca na resztę.**

### Task D2: Reszta Katalogu

Zapis i tworzenie wersji, usuwanie, kursy i wersje kursów, słowniki — tym samym wzorcem; usunięcie ogólnego `EditorialTransitionHandler` i pozostałych „claimów”.

### Task D3: Aktywność

Agregaty ze stanem w pamięci i współbieżnością optymistyczną; konsument `QuizCompleted` i przyjmowanie zdarzeń klienta na tym samym potoku.

### Task D4: Porządki

DTO żądań w API, regeneracja OpenAPI i klientów BFF-ów, aktualizacja `ddd-conventions.md`, dokumentów kontraktów i README.
