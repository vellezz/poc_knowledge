# Materiały — doprowadzenie do układu wzorca organizacji

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task.

**Goal:** Repozytorium ma wyglądać i czytać się jak serwis zbudowany według wzorca organizacji (`dotnet_template`): czysta architektura w osobnych projektach, jeden serwis domenowy, cienkie BFF-y — bez własnych wynalazków tam, gdzie wzorzec ma odpowiedź.

**Architecture:** `Materials.Domain` → `Materials.Application` → `Materials.Infrastructure` → `Materials.Api` / `Materials.Worker`, kontrakty zdarzeń w `Materials.Contracts`. Katalog i aktywność to obszary jednego serwisu (jak `Materials` + `Library` w serwisie Knowledge wzorca), z jednym kontekstem zapisu i jednym kontekstem odczytu. Każdy BFF jest osobnym projektem z własnymi kontrolerami i klientem Refit.

**Tech Stack:** .NET 10, EF Core + SQL Server, MediatR 12.5.0, FluentValidation, MassTransit 8.5.12 (outbox/inbox EF), RabbitMQ, Meilisearch, Refit + Refitter, xUnit v3, Testcontainers.

**Spec:** `docs/spec/materials-domain.md`. Wzorzec: `.superpowers/reference/template-digest.md` (streszczenie; sam wzorzec jest tylko do czytania — nie kopiować kodu, nigdy tam nie wypychać).

**Zastępuje:** niezrealizowane części `2026-12-01-ddd-restructure-and-bff.md` (R6b, R7, etap D). Zrobiona praca (model domenowy, API MVC z zakresami, OpenAPI, transport, BFF-y experience, pilot D1) jest materiałem wejściowym — kod się przenosi i upraszcza, nie pisze od zera.

## Dlaczego ten plan

Użytkownik, 2026-12-01: „nie ma clean architecture, wspólny BFF z kontrolerami wołający serwis, metody nie wiadomo co robiące, jeden wielki śmietnik”; wybrał „układ jak w szablonie”. Przyczyna: wcześniejsze decyzje kontrolera odchodziły od wzorca (serwis jako jeden projekt z folderami, wspólna biblioteka BFF z kontrolerami i ręcznym przekazywaniem bajtów, własny outbox, dwa konteksty i `ContextMap`), a model domenowy był dokładany do starych procedur.

## Global Constraints

Zasada nadrzędna: **gdzie wzorzec ma odpowiedź, stosujemy ją.** Odstępstwa tylko z listy poniżej (decyzje użytkownika) — każde inne wymaga wpisu „Ruling” w dzienniku z uzasadnieniem.

Układ:

```
src/
  Services/Materials/
    Materials.Domain/          # agregaty, obiekty wartości, zdarzenia domenowe, interfejsy repozytoriów; tylko BCL
    Materials.Contracts/       # zdarzenia integracyjne, typy proste, bez zależności
    Materials.Application/     # Features/{Agregat}/{PrzypadekUżycia}/, walidatory, translatory zdarzeń, zakresy, potok
    Materials.Infrastructure/  # Persistence/Write, Persistence/Read, Features/ (handlery zapytań), Search, Messaging, Migrations
    Materials.Api/             # Controllers/, żądania, Program.cs, openapi/
    Materials.Worker/          # Consumers/, dostarczanie outboxa, Program.cs
  Bff/
    Mental.Bff/                # Controllers/, Clients/Materials (Refitter), Program.cs
    Fizjo.Bff/
    Admin.Bff/
tests/
  Materials.Domain.Tests/  Materials.Application.Tests/  Materials.IntegrationTests/
  Materials.ArchitectureTests/  Mental.Bff.Tests/  Fizjo.Bff.Tests/  Admin.Bff.Tests/
```

Reguły kodu (ze wzorca):

- **Domena:** agregat z prywatnymi setterami i metodami w języku domeny; metoda = płaskie strażniki w jednej linii (`if (…) return XErrors.Nazwa;`), zmiana stanu, `Raise(zdarzenie)`, `return`. Błędy jako nazwane stałe w `{Agregat}Errors`. Bez „ifologii”: żadnych bloków rozpakowujących wynik (`.Failure!`, `is { IsSuccess: false }`), żadnej ogólnej maszynerii typu `Transition(to)`/`ApplyStep`. Czas jako parametr. Odwołania między agregatami tylko przez identyfikator. Jeden folder na agregat (`{Agregat}/`, `Events/`), wspólne pojęcia w `Common/`.
- **Aplikacja:** `Features/{Agregat}/{PrzypadekUżycia}/` z rekordem komendy/zapytania (bez sufiksu), walidatorem FluentValidation (kształt wejścia; reguły biznesowe zostają w agregacie) i handlerem komendy. Handler: zamień identyfikator → wczytaj z repozytorium → wywołaj jedną metodę agregatu → zwróć jej wynik. Nigdy `SaveChanges`, transakcja, `try/catch`. Jedna komenda zmienia jeden agregat; wyjątki opisane w kodzie. Komenda niesie tylko intencję; użytkownik z `ICurrentUser`, czas z `IClock`. Potok: Logging → Authorization (`[RequiresScope]`) → Validation → Transaction.
- **Infrastruktura:** handlery zapytań w `Features/` na kontekście odczytu z płaskimi modelami `…Row`; repozytoria `internal sealed`, jedno na agregat, bez zapisu; jeden kontekst zapisu (właściciel schematu i migracji, implementuje `IUnitOfWork`) i jeden kontekst odczytu; współbieżność optymistyczna (`rowversion`) + unikalne indeksy mapowane na konflikty.
- **Zdarzenia:** zdarzenie domenowe → translator w `Application/IntegrationEvents/` → outbox EF MassTransit w tej samej transakcji. Api tylko zapisuje outbox; Worker dostarcza i konsumuje (inbox).
- **Api:** cienkie kontrolery MVC (`ISender` + wspólne mapowanie wyniku), rekordy żądań osobno od komend, OpenAPI zatwierdzony w repozytorium.
- **BFF:** osobny projekt na BFF; kontrolery w projekcie BFF-a; akcja zwraca DTO z wywołania wygenerowanego klienta Refit, nagłówki i status ustawia jawnie tylko tam, gdzie trzeba; bez bazy, bez referencji do innych projektów. Każdy BFF samodzielny (zmiana 2026-12-02: bez wspólnej biblioteki; przekazywanie tokenu, filtr błędów serwisu i 503/504 w każdym BFF-ie).
- **Budowa:** `TreatWarningsAsErrors`, nullable, centralne wersje pakietów, jeden publiczny typ na plik.

Decyzje użytkownika, które zostają mimo wzorca:

- Konwencja nazw bazy organizacji (prefiksy tabel i kolumn, `PK_/FK_/IX_/UQ_/CK_/DF_`, jawne literały) i `datetime2` UTC. Tabele MassTransit zachowują nazwy biblioteki.
- Stronicowanie kursorem; istniejące kody błędów i statusy HTTP (w tym 422 z `errors[]`).
- Każde experience ma własny BFF; `experience` i `language` to parametry żądania do serwisu; ETag/304 i `Accept-Language` po stronie BFF-a.
- Uprawnienia przez zakresy, użytkownik z `sub`; `materials.search.reindex` dla przebudowy indeksu.
- Domyślny poziom izolacji READ COMMITTED; bez Redisa; magazyn plików na SeaweedFS; brak funkcji usuwania danych użytkownika.
- Brak projektów `Framework` wzorca (istnieją tylko w monorepo organizacji): potrzebne klocki (`AggregateRoot`, `Result`, `ICommand`, zachowania potoku, bazy kontekstów) leżą w odpowiedniej warstwie serwisu i są jedynym miejscem do podmiany przy przeniesieniu do monorepo.

Zachowanie widoczne przez HTTP i treść zdarzeń nie zmieniają się, o ile zadanie nie mówi inaczej. Repozytorium nie ma zdalnego — nie dodawać, nie wypychać.

## Review Focus

1. **Zgodność ze wzorcem, nie tylko poprawność:** każdy przegląd sprawdza układ plików, kształt handlera i metody agregatu względem streszczenia wzorca i odrzuca własne wynalazki.
2. **Czytelność bez kontekstu:** nazwa metody mówi, co robi; żadnych pomocników „nie wiadomo po co”; komentarz tłumaczy regułę domeny.
3. **Niezmienniki pod współbieżnością** po przejściu na współbieżność optymistyczną i outbox MassTransit: jeden zwycięzca, jedno zdarzenie, brak 500.
4. **Granice projektów:** Domain bez zależności, Application bez EF, BFF bez referencji do serwisu — pilnowane testami architektury po nazwach zestawów.
5. **Brak martwego kodu po przenosinach:** stare `Shared`, `ContextMap`, własny outbox, `Bff.Experience.Shared` znikają w całości.

---

### Task T1: Układ projektów jak we wzorcu

Przeniesienie istniejącego kodu do projektów z sekcji „Układ” bez zmiany zachowania: `Catalog/Domain` + `Activity/Domain` + klocki domenowe z `Shared` → `Materials.Domain` (foldery agregatów; obszar aktywności jako `Library/…`); analogicznie Application, Infrastructure, Api; nowy pusty `Materials.Worker` (host bez konsumentów — przyjdą w T4; do tego czasu dostarczanie i konsument zostają tam, gdzie są). Referencje projektów dokładnie jak we wzorcu (Api → Application, Infrastructure; Infrastructure → Application; Application → Domain, Contracts). Testy: domenowe → `Materials.Domain.Tests`, integracyjne → `Materials.IntegrationTests`, architektury → `Materials.ArchitectureTests` z regułami po nazwach zestawów (zastępują reguły po przestrzeniach nazw). `src/Bff.*` → `src/Bff/` (jeszcze w obecnym kształcie; przebudowa w T5). Na tym etapie dwa konteksty EF i `ContextMap` mogą zostać jako foldery wewnątrz nowych projektów.

- Wszystkie testy zielone, asercje nietknięte; `has-pending-model-changes` czyste; OpenAPI bez zmian treści (ścieżka pliku: `Materials.Api/openapi/Materials.Api.json`).
- Raport: mapa „skąd → dokąd”, lista naruszeń reguł architektury, które wyszły po rozdzieleniu na projekty, i jak je usunięto.
- Commit(y): `refactor: clean architecture projects per organisation template`.

### Task T2: Jeden serwis, jeden model zapisu

Jeden `MaterialsWriteDbContext` (agregaty, właściciel schematu i migracji, `IUnitOfWork`) i jeden `MaterialsReadDbContext` (modele `…Row`, bez śledzenia, bez migracji) w schemacie `materials`; jedna migracja `Initial` wygenerowana na nowo (nic nie jest wdrożone); nazwy tabel i kolumn według konwencji organizacji. `ContextMap` znika: obszar aktywności czyta fakty o katalogu przez repozytoria/zapytania tego samego serwisu. Znikają zdublowane modele i testy „zgodności dwóch mapowań”.

- Testy integracyjne zielone bez zmian asercji (poza nazwami schematu w testach schematu).
- Commit(y): `refactor(persistence): single write and read context`.

### Task T3: Potok aplikacji i model domenowy w stylu wzorca — katalog

Potok Logging → Authorization → Validation → Transaction; `ICurrentUser`, `IClock`, `[RequiresScope]`; FluentValidation dla kształtu wejścia (dotychczasowe ręczne walidatory); wszystkie komendy katalogu jako przypadki użycia nazwane intencją z handlerem „wczytaj → metoda → zwróć” i metodami agregatów w stylu płaskich strażników (dokończenie pilota D1 na: zapis i tworzenie wersji, usuwanie, kursy i wersje kursów, słowniki). Ogólna maszyneria obiegu znika. Współbieżność optymistyczna; testy mechaniki zastąpione testami niezmienników.

- `Materials.Application.Tests`: handlery, walidatory, translatory na atrapach.
- Commit(y): `refactor(catalog): use cases and aggregates in template style`.

### Task T4: Zdarzenia jak we wzorcu — outbox MassTransit i Worker

Outbox i inbox EF MassTransit na kontekście zapisu; Api tylko zapisuje, `Materials.Worker` dostarcza i konsumuje. Indeksowanie wyszukiwarki staje się konsumentem własnych zdarzeń w Workerze (niezależne od publikacji na brokera z natury). Konsument `QuizCompleted` w Workerze. Własny outbox i dispatcher znikają. Nazwy wymienników i typów wiadomości bez zmian (test przypinający zostaje).

- Testy na kontenerach: broker niedostępny → zapis działa, dostarczenie po powrocie; Meilisearch niedostępny → ponowienia konsumenta bez duplikatów publikacji; duplikat `QuizCompleted` → jedno ukończenie.
- Commit(y): `refactor(messaging): masstransit outbox and worker`.

### Task T5: Obszar aktywności (Library) w stylu wzorca

Agregaty aktywności ze stanem w pamięci i współbieżnością optymistyczną; przyjmowanie zdarzeń klienta, ulubione, oceny, zapisy na kursy i ukończenia jako przypadki użycia w tym samym stylu co T3; idempotencja zdarzeń klienta zostaje.

- Commit(y): `refactor(library): use cases and aggregates in template style`.

### Task T6: BFF-y jak we wzorcu

`Mental.Bff`, `Fizjo.Bff`, `Admin.Bff` jako osobne projekty z własnymi kontrolerami; klient Refit generowany Refitterem z OpenAPI serwisu (typowany, `Task<T>`; `IApiResponse<T>` tylko dla operacji z nagłówkami/statusem), akcja = jedno wywołanie; bez wspólnej biblioteki. `Bff.Experience.Shared` i ręczne przekazywanie bajtów (buforowanie, limitowane strumienie, własne parsowanie parametrów) znikają. Zostają: stała experience hosta, język z `Accept-Language`, ETag/304 dla szczegółów, 503/504, ponowienia tylko dla odczytów. Testy BFF-ów przeniesione, uproszczone tam, gdzie testowały usuniętą maszynerię.

- Commit(y): `refactor(bff): one project per BFF, thin controllers`.

### Task T7: Magazyn plików, dokumentacja, porządki

Magazyn na SeaweedFS (port w Application, implementacja S3 w Infrastructure, kontener w testach), README repozytorium, aktualne `docs/contracts/*`, usunięcie martwego kodu i nieaktualnych dokumentów planów; lista drobnych uwag z dzienników rozpatrzona.

- Commit(y): `feat(storage): media storage on SeaweedFS`, `docs: readme and contracts`.
