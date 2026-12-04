# Serwis materiałów — plan implementacji

> **Zastąpiony przez** `2026-12-01-ddd-restructure-and-bff.md`, a on przez `2026-12-02-template-alignment.md`. Zostaje jako
> historia: układ projektów, moduły Katalog i Aktywność z dwoma kontekstami oraz własny outbox opisane niżej już nie istnieją.
> Aktualny stan opisuje `README.md` i `docs/contracts/`.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Zbudować serwis materiałów (moduły Katalog i Aktywność) z parserem rozszerzonego markdownu, obiegiem redakcyjnym, API dla BFF-ów, wyszukiwaniem w Meilisearch i zdarzeniami przez outbox.

**Architecture:** Jeden host ASP.NET Core (minimal API) nad dwoma modułami, które się nie znają: `Materials.Catalog` (schemat `catalog`) i `Materials.Activity` (schemat `activity`), każdy z własnym `DbContext` i własną tabelą outbox. Parser treści jest czystą biblioteką `Materials.Markup` bez dostępu do bazy. Zapytania przekrojowe i porty między modułami składa wyłącznie host `Materials.Api`. Wyszukiwanie i magazyn plików siedzą za własnymi interfejsami.

**Tech Stack:** .NET 10 (`net10.0`), ASP.NET Core minimal API, EF Core 10 + SQL Server, MediatR, MassTransit + RabbitMQ, Markdig (parser markdownu wskazany w specyfikacji; najnowsza stabilna wersja), Meilisearch (oficjalny klient .NET), AWSSDK.S3, xUnit, Testcontainers (MsSql, RabbitMQ, Meilisearch, SeaweedFS), `WebApplicationFactory`. Wersje pakietów: najnowsze stabilne w dniu Task 1, przypięte w `Directory.Packages.props`.

**Spec:** `docs/spec/materials-domain.md` — wykonawca czyta ją razem z planem; tabele modelu i tabele bloków w specyfikacji są wiążące i plan ich nie powtarza.

## Global Constraints

- Moduły `Materials.Catalog` i `Materials.Activity` nie mają do siebie referencji projektowych ani kluczy obcych między schematami. Pilnuje tego test architektury.
- Serwis nie woła innych serwisów domenowych (testów, ćwiczeń, rejestru mediów). Na zewnątrz wychodzą tylko zdarzenia z outboxa, zapisane w tej samej transakcji co zmiana danych.
- Experience i język to kody ze słowników (`string`), nigdy `enum`. Nowy wpis w słowniku nie wymaga migracji ani wdrożenia.
- Markdown jest źródłem prawdy. `BodyJson`, `BodyText`, spis odwołań i spis mediów są wyliczane przy zapisie; API czytelnika nigdy nie zwraca markdownu.
- Treść niezgodna z formatem nie zostaje zapisana (HTTP 422 z listą błędów i numerami linii).
- Katalog: usuwanie miękkie. Aktywność: usuwanie twarde.
- Każdy odczyt czytelnika jest zawężony do experience z tokenu i języka żądania; brak wersji w tym języku = 404 / pominięcie, bez języka zastępczego.
- Listy: stronicowanie kursorem (keyset), nigdy numerem strony.
- Kody w bazie i API po angielsku, małymi literami: typy `article|lesson|audio|video`, stany `draft|in_review|approved|published|withdrawn`, role odwołań `checks|suggests`, role osób `author|reviewer`.
- **Nazewnictwo bazy wg konwencji organizacji** (`vellezz/ef_naming_convention_enforcer`, `docs/convention.md`): stosujemy samą konwencję, biblioteki nie przenosimy. Każda encja ma własne `IEntityTypeConfiguration<T>`, w którym wszystkie nazwy są jawnymi literałami: `ToTable("<prefiks5>_<nazwa>", "<schemat>")`, kolumny `<prefiks>_<nazwa>` (snake_case), klucz główny to jedna kolumna `<prefiks>_id` z nazwą `PK_<tabela>`, kolumna klucza obcego nosi nazwę kolumny docelowej (np. `covex_id`), constrainty `FK_<p>_<kolumna docelowa>`, `IX_<p>_<kolumny>`, `UQ_<p>_<kolumny>[_<opis>]`, `CK_<p>_<kolumna>`, `DF_<p>_<kolumna>`. Bez atrybutów mapujących i bez konfiguracji w `OnModelCreating` poza `ApplyConfigurationsFromAssembly`. Prefiksy tabel: Task 4 i Task 11. Nazwy klas i właściwości C# zostają jak w specyfikacji.
- Przypadki użycia to żądania MediatR (`IRequest`) w modułach; endpointy są cienkie i wołają `ISender`. Klasy `*Service` nazwane w zadaniach to logika wywoływana z handlerów.
- Zdarzenia na zewnątrz i z zewnątrz idą przez MassTransit na RabbitMQ; kontrakty wiadomości mieszkają w `Materials.Contracts`.
- `TreatWarningsAsErrors=true`, `Nullable=enable`, Central Package Management.
- Testy integracyjne chodzą na prawdziwym SQL Server i Meilisearch z Testcontainers, bez providerów in-memory. Transport zdarzeń w testach to `NullEventTransport` (Task 9), poza Task 14, który używa kontenera RabbitMQ.

## Decyzje przyjęte tam, gdzie specyfikacja milczy

Każdą z nich można zmienić przed startem; zmiana po Task 4 kosztuje migrację.

| # | Temat | Przyjęte |
|---|---|---|
| D1 | 21 czy 22 typy bloków | Specyfikacja wymienia 7 bloków zwykłych + 15 specjalnych = 22, a mówi o 21. Cytat `>` i `:::quote` dają ten sam typ JSON `quote`, co daje 21. |
| D2 | Transport zdarzeń | MassTransit na RabbitMQ (potwierdzone). Tabela outbox zostaje własna, wg modelu ze specyfikacji i konwencji nazw; dispatcher publikuje przez port `IEventTransport`, którego implementacją jest MassTransit (Task 14). Wbudowanego outboxa EF z MassTransit nie używamy: ma własne tabele poza konwencją i jeden kontekst na magistralę. |
| D3 | Kody mediów przy zapisie | Sprawdzana tylko składnia kodu. Istnienia w rejestrze mediów serwis nie sprawdza (zakaz wołania innych serwisów); robi to panel/BFF. |
| D4 | Uwierzytelnienie | JWT bearer wystawiany przez BFF. Claimy: `sub` (użytkownik, `string` do 64 znaków), `experience` (tokeny BFF experience), `role` = `author|reviewer|editor|operator` (BFF administracyjny), `scope=materials.internal` (wywołania techniczne). Język: nagłówek `Accept-Language` z dokładnym kodem ze słownika; brak lub nieznany = 400. |
| D5 | Uprawnienia ról | `author`: tworzy, edytuje szkic, wysyła do recenzji. `reviewer`: zatwierdza / odrzuca z komentarzem. `editor`: wszystko, co autor, plus publikacja, wycofanie, słowniki. `operator`: wszystko plus miękkie usunięcie. |
| D6 | Stan poprzedniej opublikowanej wersji | Publikacja nowej wersji przenosi poprzednią w tym samym języku do `withdrawn` z komentarzem `superseded` w `WorkflowLog`; `ContentWithdrawn` wychodzi tylko przy jawnym wycofaniu. |
| D7 | Nieaktualne tłumaczenia | Bez nowej kolumny: `isStale` wyliczane przy odczycie — tłumaczenie jest nieaktualne, gdy w języku wersji źródłowej opublikowano wersję z `IsMajorChange` o `VersionNo` wyższym niż `SourceVersionId`. |
| D8 | Słowniki | Tabele `catalog.Experience(Code, Name)` i `catalog.Language(Code, Name, Collation)`; seed: języki `pl` (`Polish_100_CI_AI`), `en` (`Latin1_General_100_CI_AI`); experience `mental`, `fizjo`. |
| D9 | Pozycja czytania per język | Dodatkowa tabela `activity.UserContentPosition(UserId, ContentId, Language, Position, UpdatedAt)`; `UserContentState.MaxPosition` zostaje jako najwyższa pozycja ostatnio czytanego języka. |
| D10 | Zaliczone quizy | Dodatkowa tabela `activity.UserQuizCompletion(UserId, QuizCode, CompletedAt)`, zasilana zdarzeniem `QuizCompleted`. Kontrakt jest założony po naszej stronie (D17); konsument jest zarejestrowany od razu i po prostu nie dostaje wiadomości, dopóki nie powstanie serwis testów. |
| D11 | „Materiału nie usuwa się bez usunięcia jego quizu” | Miękkie usunięcie zwraca 409 z listą kodów, dopóki którakolwiek nieusunięta wersja ma odwołanie `kind=quiz, role=checks`. |
| D12 | `Level`, `AgeBand` | Krótkie kody tekstowe (do 32 znaków) bez słownika; filtr po równości. |
| D13 | Rozmiar paczki offline | `OfflineSizeBytes` podaje panel przy zapisie wersji (serwis nie zna rozmiarów plików). |
| D14 | Odmiana słów w wyszukiwaniu | Dostarczana od razu, łącznie ze słowami zmieniającymi temat („sen/snu”, „pies/psa”) — decyzja z 2026-11-30. Sam stemmer regułowy takich słów nie obsłuży, więc używamy lematyzatora słownikowego: pakiety NuGet `Morfologik.Stemming` + `Morfologik.Polish` (stabilne 2.1.7; słownik polskiej odmiany jest plikiem w pakiecie, nic nie trafia do bazy). Sprowadza każdą formę do formy podstawowej („psa” → „pies”). Lematyzator jest dobierany po kodzie języka: `pl` → Morfologik; język bez lematyzatora (na start także `en`) działa na samym Meilisearch (literówki + prefiks). Nowy język nadal nie wymaga zmian, dopóki nie chcemy dla niego odmiany. |
| D15 | Magazyn plików | `IMediaStorage` + implementacja S3 powstają jako biblioteka `Materials.Storage` (Task 13) dla rejestru mediów; host materiałów jej nie używa. |
| D16 | Klucze a konwencja nazw | Konwencja wymaga klucza głównego `<prefiks>_id`, więc tabele „kod + język” (`Tag`, `Person`, `Term`) i tabele łączące wersję z kodami dostają klucz zastępczy `Guid` oraz indeks unikalny `UQ_…` na kluczu naturalnym. Tak samo tabele Aktywności (`UQ` na `UserId` + `ContentId` itd.). Kody ze słowników (experience, język, tag, osoba) są zwykłymi kolumnami własnymi bez klucza obcego; istnienie kodu sprawdza zapis wersji. |
| D17 | Kontrakty z serwisami testów i ćwiczeń | Zakładamy je sami. `QuizCompleted`: wymagane `EventId`, `UserId`, `QuizCode`, `CompletedAt`; opcjonalne `AttemptId`, `Score`, `Language`. Materiały reagują tylko na pola wymagane; samo nadejście zdarzenia oznacza zaliczenie (próg należy do serwisu testów). `ExerciseCompleted` nas nie dotyczy. Pobranie danych quizów i ćwiczeń po kodach to sprawa BFF. |
| D18 | Redis | Na razie niepodpinany (decyzja z 2026-11-30); docelowo prawdopodobnie jako cache L2. Serwis nie ma żadnej pamięci podręcznej; opublikowana wersja jest niezmienna, więc cache po `versionId` da się dodać później bez unieważniania. |

### D19 — identyfikatory zewnętrzne to GUID-y, nie tekst (decyzja z 2026-11-30, nadrzędna wobec treści zadań)

Dotyczy wyłącznie rzeczy, które należą do innych serwisów: **quiz, test, ćwiczenie, narzędzie** (blok `:::embed`, lista „co dalej”) oraz **pliki z rejestru mediów** (`media:…`, pole `media=`, zdjęcie autora). Nasze własne kody — slug materiału (`content:…`, `:::content`), pojęcie (`term:`), źródło (`cite:`), tag, osoba, experience, język, id bloków — zostają czytelnym tekstem.

- **Zapis w markdownie i w API (wejście i wyjście, także `BodyJson`):** GUID zakodowany base62, zawsze 22 znaki. Alfabet `0-9A-Za-z` (w tej kolejności, wartości 0–61), liczba 128-bitowa z 16 bajtów GUID-a w kolejności big-endian (`Guid.ToByteArray(bigEndian: true)`), dopełniona z lewej znakiem `0`. Rozróżnia wielkość liter. Dekodowanie odrzuca inną długość, znaki spoza alfabetu i wartości ≥ 2^128. Przykład: `00000000-0000-0000-0000-000000000001` ↔ `0000000000000000000001`.
- **Kodek:** `Materials.Markup.ExternalId` — `static string Format(Guid id)`, `static bool TryParse(string? text, out Guid id)`. Jedyna implementacja w serwisie; Katalog i host używają jej przez referencję do `Materials.Markup`.
- **Walidacja treści:** kod medium i kod w `:::embed`, który nie jest poprawnym base62-GUID-em → `invalid_code`. Unikalność odwołań zewnętrznych i mediów liczona po zdekodowanym GUID-zie.
- **Baza (`uniqueidentifier`, nigdy tekst):** `cvmed_media_id`; `persx_photo_media_id`; `cvfol_external_id` (lista „co dalej” wskazuje tylko `quiz|exercise|test|tool`); spis odwołań ma dwie kolumny — `cvref_external_id` dla rodzajów zewnętrznych i `cvref_code` dla `content|term` — z `CK_cvref_cvref_external_id_xor_code` (dokładnie jedna niepusta); `uqcom_quiz_id` w Aktywności.
- **Zdarzenia i porty między modułami:** typ `Guid` (`QuizCompleted.QuizId`, `VersionFacts.RequiredQuizIds`). W zdarzeniach GUID serializuje się standardowo; base62 jest tylko formą dla markdownu i REST.
- **Nazwy w zadaniach:** wszędzie, gdzie zadanie mówi o „kodzie” quizu, testu, ćwiczenia, narzędzia lub pliku (`MediaCode`, `QuizCode`, `RequiredQuizCodes`, `code=` w `:::embed`, parametr `code` w `/v1/references` i `/admin/where-used` dla tych rodzajów), obowiązuje ten punkt: w API pole zachowuje nazwę z zadania i niesie base62, w bazie i w C# jest to `Guid` z nazwą `…Id`.

### D20 — czas w bazie: `datetime2` w UTC, zegar aplikacji (decyzja z 2026-11-30)

- Każdy znacznik czasu w obu schematach to kolumna `datetime2` z wartością w UTC (konwencja organizacji); `datetimeoffset` nie jest używany. Sama data (termin przeglądu) zostaje typem `date`.
- W C#, w API i w zdarzeniach typem pozostaje `DateTimeOffset` (ISO 8601 z przesunięciem `+00:00`); konwersję na `datetime2` UTC robi jeden wspólny konwerter ustawiony konwencją typu w `ConfigureConventions` każdego kontekstu, nie w pojedynczych konfiguracjach.
- Źródłem czasu jest wstrzykiwany `TimeProvider` aplikacji; serwis nie pyta bazy o godzinę. Kolejność zmian dla synchronizacji wyznacza `rowversion`, nie czas.
- Izolacja transakcji: domyślne `READ COMMITTED` (blokujące) jest trybem głównym; `READ_COMMITTED_SNAPSHOT` nie jest nigdzie włączane.

## Review Focus

1. **Powtórzone i nieuporządkowane zdarzenia offline:** ten sam `clientEventId` dwa razy, postęp 30% po 80%, zdarzenie dla nieistniejącego `contentId` — nic się nie dubluje, nic nie cofa, nieznany materiał jest pomijany bez błędu 500. → testy w Task 11.
2. **Markdown z prawdziwego edytora:** końce linii CRLF, niezamknięty `:::`, zduplikowane id, surowy HTML, treść > 1 MB — błąd walidacji z numerem linii, a dopisywanie id nie psuje CRLF. → testy w Task 2 i 3.
3. **Równoczesna praca redakcji:** dwie osoby zapisują ten sam szkic; dwie publikacje tego samego materiału i języka naraz — druga dostaje 409, w bazie zostaje jedna opublikowana wersja. → testy w Task 5 i 6.
4. **Wyciek poza experience lub język:** materiał spoza experience z tokenu albo bez wersji w języku żądania nie pojawia się w szczegółach, liście, pobraniu po kodach, wyszukiwaniu, ulubionych ani historii. → testy w Task 8, 10 i 12.
5. **Meilisearch albo broker niedostępny przy publikacji:** publikacja się udaje, wiadomość zostaje w outboxie i jest ponawiana; indeks dogania po powrocie usługi. → testy w Task 9 i 10.

## Struktura plików

```
Materials.sln
Directory.Build.props            # net10.0, Nullable, TreatWarningsAsErrors
Directory.Packages.props         # Central Package Management
docker-compose.yml               # mssql, rabbitmq, meilisearch, seaweedfs (dev)
src/
  Materials.Contracts/           # rekordy zdarzeń (wiadomości MassTransit), bez zależności
  Materials.Shared/              # OutboxMessage, zapis do outboxa, porty IEventTransport/IEventSubscriber, Cursor
  Materials.Markup/              # MarkupProcessor: parsowanie, walidacja, id, BodyJson, BodyText, odwołania
  Materials.Catalog/             # encje, CatalogDbContext, migracje, serwisy zapisu/obiegu/odczytu
  Materials.Activity/            # encje, ActivityDbContext, migracje, przyjmowanie zdarzeń, ukończenia, porty
  Materials.Search/              # ISearchIndex + MeilisearchIndex
  Materials.Storage/             # IMediaStorage + S3MediaStorage
  Materials.Api/                 # host: auth, endpointy, kompozycja modułów, dispatcher outboxa, transport
tests/
  Materials.Markup.Tests/        # czyste testy jednostkowe + plik sample.md ze specyfikacji
  Materials.IntegrationTests/    # Testcontainers + WebApplicationFactory, testy architektury
```

Endpointy w `Materials.Api/Endpoints/` — jeden plik na grupę (`AdminContentEndpoints.cs`, `ReaderContentEndpoints.cs`, `ActivityEndpoints.cs` itd.). Serwisy modułów w folderach według funkcji (`Catalog/Versions/`, `Catalog/Workflow/`, `Catalog/Reading/`, `Catalog/Courses/`, `Catalog/Dictionaries/`).

---

### Task 1: Szkielet rozwiązania i infrastruktura testów

**Files:**
- Create: `Materials.sln`, `Directory.Build.props`, `Directory.Packages.props`, `.gitignore`, `.editorconfig`, `docker-compose.yml`, wszystkie pliki `.csproj` ze struktury powyżej
- Create: `src/Materials.Api/Program.cs`
- Test: `tests/Materials.IntegrationTests/Infrastructure/MaterialsAppFixture.cs`, `tests/Materials.IntegrationTests/ArchitectureTests.cs`, `tests/Materials.IntegrationTests/HealthTests.cs`

**Interfaces:**
- Produces: `MaterialsAppFixture` (kolekcja xUnit `"app"`): startuje kontenery SQL Server i Meilisearch, wystawia `HttpClient CreateClient(TestIdentity identity)`, `Task ResetAsync()` (czyści obie bazy między testami) oraz `T Service<T>()`. `TestIdentity` ma fabryki `Reader(string userId, string experience, string language)`, `Admin(string role, string userId = "panel-1")`, `Internal()` i podpisuje JWT kluczem symetrycznym z konfiguracji testowej.
- Produces: `GET /health` → 200.

- [ ] **Step 1:** `git init`, utwórz rozwiązanie i projekty (`dotnet new`, `dotnet sln add`, `dotnet add reference`). Referencje: `Api` → wszystkie; `Shared` → `Contracts`; `Catalog` → `Shared`, `Markup`; `Activity` → `Shared`; `Search`, `Storage`, `Contracts` → nic z projektu. MediatR rejestruje handlery z `Catalog`, `Activity` i `Api`.
- [ ] **Step 2:** Napisz testy, które mają nie przejść:

```csharp
[Fact] public void Catalog_and_Activity_do_not_reference_each_other()
{
    typeof(CatalogDbContext).Assembly.GetReferencedAssemblies().Select(a => a.Name)
        .Should().NotContain("Materials.Activity");
    typeof(ActivityDbContext).Assembly.GetReferencedAssemblies().Select(a => a.Name)
        .Should().NotContain("Materials.Catalog");
}

[Fact] public async Task Health_returns_200()
    => (await fixture.CreateClient(TestIdentity.Internal()).GetAsync("/health"))
        .StatusCode.Should().Be(HttpStatusCode.OK);
```

- [ ] **Step 3:** Uruchom `dotnet test` — oczekiwany błąd kompilacji (brak `CatalogDbContext`, `ActivityDbContext`, fixture).
- [ ] **Step 4:** Dodaj puste `CatalogDbContext` (domyślny schemat `catalog`) i `ActivityDbContext` (schemat `activity`), `Program.cs` z health checkiem i uwierzytelnieniem JWT wg D4, fixture z Testcontainers. Każdy kontekst ma własną tabelę historii migracji w swoim schemacie.
- [ ] **Step 5:** `dotnet test` — PASS. `docker compose config` — bez błędów.
- [ ] **Step 6:** Commit: `chore: solution skeleton, test infrastructure`.

---

### Task 2: Markup — parsowanie i walidacja składni

**Files:**
- Create: `src/Materials.Markup/MarkupProcessor.cs`, `MarkupResult.cs`, `MarkupError.cs`, `Parsing/MarkdownPipelineFactory.cs`, `Validation/SyntaxValidator.cs`, `Validation/BlockSpecs.cs`
- Test: `tests/Materials.Markup.Tests/ValidationTests.cs`, `tests/Materials.Markup.Tests/Samples/sample.md` (przykład ze specyfikacji, sekcja „Format treści”, słowo w słowo)

**Interfaces:**
- Produces:

```csharp
public static class MarkupProcessor
{
    public const int FormatVersion = 1;
    public const int SchemaVersion = 1;
    public const int MaxBodyLength = 1_000_000; // znaków
    public static MarkupResult Process(string markdown);
}
public sealed record MarkupError(string Code, int Line, string Message);
```

- Kody błędów (stałe w `MarkupErrorCodes`): `unknown_block`, `unknown_field`, `missing_field`, `invalid_field_value`, `invalid_block_content`, `nested_block`, `unclosed_block`, `html_not_allowed`, `h1_not_allowed`, `heading_level_skipped`, `code_not_allowed`, `table_too_wide`, `list_too_deep`, `image_url_not_allowed`, `image_alt_missing`, `link_scheme_not_allowed`, `inline_not_allowed`, `gallery_size`, `invalid_id`, `duplicate_id`, `invalid_code`, `body_too_large`.

- [ ] **Step 1: Spike Markdig.** Test, który parsuje `sample.md` potokiem z rozszerzeniami custom containers, generic attributes, pipe tables, task lists i sprawdza, że `:::stat{#st1 value="7–9 h" label="..."}` daje kontener o nazwie `stat` z atrybutami `id=st1`, `value`, `label`. Jeśli gotowe rozszerzenia nie rozdzielają nazwy od `{...}` w linii otwierającej albo gubią wartości w cudzysłowie, napisz własny `BlockParser` dla `:::` w `Parsing/` — reszta planu się nie zmienia. Wynik spike'a zapisz w komentarzu nad `MarkdownPipelineFactory` (wersja Markdig, których rozszerzeń użyto).
- [ ] **Step 2:** Napisz testy walidacji (mają nie przejść). `sample.md` → `IsValid == true`, zero błędów. Dla każdego wiersza poniżej osobny `[Theory]` case: wejście → dokładnie jeden błąd o podanym kodzie i linii.

| Wejście | Kod |
|---|---|
| `# Tytuł` | `h1_not_allowed` |
| `## A {#a}` + `#### B {#b}` | `heading_level_skipped` (linia 3) |
| pierwszy nagłówek `### A` | `heading_level_skipped` |
| `<b>x</b>` w akapicie; blok `<div>` | `html_not_allowed` |
| blok ```` ``` ````; kod wcięty; `` `x` `` w tekście | `code_not_allowed` |
| tabela 4 kolumny | `table_too_wide` |
| lista z 3 poziomami | `list_too_deep` |
| `![a](https://x/y.png)` | `image_url_not_allowed` |
| `![](media:kod)` | `image_alt_missing` |
| `[x](http://a)`, `[x](mailto:a@b)`, `[x](javascript:1)` | `link_scheme_not_allowed` |
| `~~x~~`, obraz w środku akapitu z tekstem | `inline_not_allowed` |
| `:::foo{#a}` … `:::` | `unknown_block` |
| `:::callout{#a variant=info color=red}` | `unknown_field` |
| `:::callout{#a}` | `missing_field` |
| `:::callout{#a variant=big}`; `:::embed{#e kind=game code=x}` | `invalid_field_value` |
| `:::video{#v media=x}` z akapitem w środku; `:::takeaways` z listą numerowaną; `:::steps` z listą punktowaną | `invalid_block_content` |
| `:::gallery` z 1 i z 11 obrazami | `gallery_size` |
| `:::callout` wewnątrz `:::expandable` | `nested_block` |
| `:::callout{#a variant=info}` bez zamknięcia | `unclosed_block` |
| dwa bloki `{#a}` | `duplicate_id` (linia drugiego) |
| `{#a_b}`, `{#ą}` | `invalid_id` |
| `[x](content:Zły Kod)`, `:::video{#v media="a b"}` | `invalid_code` |
| 1 000 001 znaków | `body_too_large` |

Dodatkowo: nagłówki `###` wewnątrz `:::faq` nie podlegają regule przeskakiwania poziomów; ten sam dokument z końcami linii CRLF daje te same błędy i te same numery linii; wiele błędów naraz jest zwracanych razem, posortowanych po linii.
- [ ] **Step 3:** `dotnet test tests/Materials.Markup.Tests` — FAIL.
- [ ] **Step 4:** Zaimplementuj walidację jako przejście po AST z białą listą typów węzłów: wszystko, czego nie ma na liście (bloki i inline'y), jest błędem. Wymagania pól i dozwoloną zawartość bloków specjalnych trzymaj w jednej tabeli `BlockSpecs` odwzorowującej tabelę „Bloki specjalne” ze specyfikacji. Wzorzec id i kodów: `^[A-Za-z0-9-]+$`. Reguła nagłówków: pierwszy to `##`, kolejny najwyżej o jeden poziom głębszy od poprzedniego.
- [ ] **Step 5:** `dotnet test tests/Materials.Markup.Tests` — PASS.
- [ ] **Step 6:** Commit: `feat(markup): parsing and validation`.

---

### Task 3: Markup — identyfikatory, BodyJson, tekst zastępczy, BodyText, odwołania

**Files:**
- Create: `src/Materials.Markup/Ids/IdAssigner.cs`, `Model/Block.cs` (+ rekordy bloków), `Model/Span.cs`, `Output/BodyJsonWriter.cs`, `Output/FallbackText.cs`, `Output/BodyTextWriter.cs`, `Output/ReferenceCollector.cs`
- Test: `tests/Materials.Markup.Tests/IdAssignmentTests.cs`, `BodyJsonTests.cs`, `BodyTextTests.cs`, `ReferenceTests.cs`, `Samples/sample.body.json` (oczekiwany wynik dla `sample.md`)

**Interfaces:**
- Produces:

```csharp
public sealed record MarkupResult(
    bool IsValid,
    IReadOnlyList<MarkupError> Errors,
    string Markdown,                          // wejście z dopisanymi id
    string BodyJson,
    string BodyText,
    IReadOnlyList<MarkupReference> References, // kolejność wystąpienia, bez duplikatów (Kind, Code)
    IReadOnlyList<string> MediaCodes,          // posortowane, bez duplikatów
    IReadOnlyList<ChecklistItemRef> ChecklistItems);
public sealed record MarkupReference(string Kind, string Code); // Kind: quiz|exercise|test|tool|content|term|cite
public sealed record ChecklistItemRef(string BlockId, string ItemId);
```

- Kształt `BodyJson` (camelCase, pola `null` pomijane; każdy blok ma `type` i `fallbackText`):

```jsonc
{ "schemaVersion": 1, "blocks": [
  { "type": "heading", "id": "s1", "level": 2, "text": "…" },
  { "type": "paragraph", "spans": [ { "text": "7–9 godzin snu", "bold": true },
      { "text": "1", "link": { "kind": "cite", "target": "z1" } } ] },   // kind: url|content|cite|term
  { "type": "list", "ordered": false, "items": [ { "spans": [], "items": [ { "spans": [] } ] } ] },
  { "type": "quote", "spans": [], "id": "q1", "author": "…", "source": "…", "variant": "pull" }, // `>`: tylko spans
  { "type": "image", "media": "fazy-snu", "alt": "…", "caption": "…" },
  { "type": "divider" },
  { "type": "table", "header": [ [ /*spans*/ ] ], "rows": [ [ [ /*spans*/ ] ] ] },
  { "type": "callout", "id": "c1", "variant": "warning", "title": "…", "blocks": [] },
  { "type": "steps", "id": "k1", "title": "…", "items": [ { "spans": [], "image": { "media": "…", "alt": "…" } } ] },
  { "type": "takeaways", "id": "t1", "title": "…", "items": [ { "spans": [] } ] },
  { "type": "checklist", "id": "l1", "title": "…", "items": [ { "id": "i1", "spans": [] } ] },
  { "type": "expandable", "id": "x1", "title": "…", "blocks": [] },
  { "type": "faq", "id": "f1", "items": [ { "id": "p1", "question": "…", "blocks": [] } ] },
  { "type": "gallery", "id": "g1", "images": [ { "media": "…", "alt": "…", "caption": "…" } ] },
  { "type": "video", "id": "v1", "media": "…", "title": "…" },        // audio tak samo
  { "type": "stat", "id": "st1", "value": "…", "label": "…" },
  { "type": "attachment", "id": "z1", "media": "…", "label": "…" },
  { "type": "content", "id": "m1", "code": "drzemki" },
  { "type": "link", "id": "n1", "url": "https://…", "title": "…", "source": "…" },
  { "type": "embed", "id": "e1", "kind": "quiz", "code": "sen-quiz-1" } ] }
```

- [ ] **Step 1:** Testy id (mają nie przejść):
  - `sample.md` (ma komplet id) → `result.Markdown == wejście` co do znaku.
  - Dokument bez żadnych id → każdy nagłówek, blok specjalny, pytanie FAQ i pozycja checklisty ma id; ponowne `Process(result.Markdown)` zwraca identyczny `Markdown` (idempotencja).
  - Nadawane id: `h{n}` dla nagłówków i pytań FAQ, `b{n}` dla bloków specjalnych, `i{n}` dla pozycji checklisty, gdzie `n` to najmniejsza liczba ≥ 1 niezajęta w dokumencie. Dokument z istniejącym `{#b1}` i jednym blokiem bez id → nowy dostaje `b2`.
  - Blok z polami, bez id: `:::callout{variant=info}` → `:::callout{#b1 variant=info}`. Blok bez klamer: `:::faq` → `:::faq{#b1}`.
  - Wejście z CRLF → wyjście z CRLF, zmienione tylko linie, do których dopisano id.
- [ ] **Step 2:** Testy wyjścia (mają nie przejść):
  - `BodyJson` dla `sample.md` równy `sample.body.json` (porównanie struktur JSON, nie tekstu).
  - Typów bloków w `sample.body.json` jest dokładnie 21 (D1).
  - `fallbackText`: bloki z tekstem → ich czysty tekst (pozycje list w osobnych liniach z `• ` lub `1. `); `image` → podpis, a gdy go brak — alt; `stat` → `"{value} — {label}"`; `video`/`audio` → `title` lub `""`; `attachment` → `label`; `link` → `"{title} ({url})"`; `content`, `embed`, `divider` → `""`; `table` → wiersze w liniach, komórki rozdzielone ` | `.
  - `BodyText` dla `sample.md`: zawiera `Dlaczego sen jest ważny`, `melatonina`, `Jeden cykl trwa około 90 minut`, `Kiedy to za mało`, `Pobierz dziennik snu`, `17–19 °C`; nie zawiera `:::`, `{#`, `s1`, `fazy-snu`, `sen-quiz-1`, `https://`, `warning`, `**`, `](`.
  - `References` dla `sample.md` = `[(cite,z1), (term,melatonina), (content,rytm-dobowy), (content,drzemki), (quiz,sen-quiz-1)]`; `MediaCodes` = `[dziennik-snu-pdf, fazy-snu, oddech-478, relaksacja-wieczorna, sypialnia-1, sypialnia-2]`; `ChecklistItems` = `[(l1,i1), (l1,i2)]`.
  - Gdy `IsValid == false`: `Markdown` to niezmienione wejście, `BodyJson`/`BodyText` puste, kolekcje puste.
- [ ] **Step 3:** `dotnet test tests/Materials.Markup.Tests` — FAIL.
- [ ] **Step 4:** Zaimplementuj. Id dopisuj do tekstu źródłowego po pozycjach z AST (`SourceSpan`), od końca dokumentu do początku, żeby pozycje się nie przesuwały; markdownu nie renderuj ponownie z AST.
- [ ] **Step 5:** `dotnet test tests/Materials.Markup.Tests` — PASS.
- [ ] **Step 6:** Commit: `feat(markup): ids, body json, fallback text, body text, references`.

---

### Task 4: Katalog — model, migracja, słowniki, outbox

**Files:**
- Create: `src/Materials.Contracts/*.cs` (rekordy zdarzeń, po jednym na plik), `src/Materials.Shared/Outbox/OutboxMessage.cs`, `Outbox/OutboxExtensions.cs`, `Outbox/EventTypeRegistry.cs`
- Create: `src/Materials.Catalog/Entities/*.cs` (po jednej encji na plik, wg tabeli „schemat catalog” + `Experience`, `Language` z D8), `CatalogDbContext.cs`, `Configurations/*.cs` (po jednej na encję), `Migrations/`
- Test: `tests/Materials.IntegrationTests/Catalog/SchemaTests.cs`, `tests/Materials.IntegrationTests/NamingConventionTests.cs`

**Interfaces:**
- Produces: encje i `CatalogDbContext` z `DbSet` dla każdej tabeli. Każda encja ma klucz `Guid Id` (D16). `ContentVersion.RowVersion` jako `rowversion`. `Type`/`State` to `enum` C# zapisywany jako tekst z Global Constraints.
- Produces: `OutboxMessage(Id, Type, Payload, CreatedAt, SentAt)` — `Type` to nazwa rekordu kontraktu, `Payload` to jego JSON; `DbContext.AddOutbox<T>(T message)` dopisuje wiersz do `DbSet<OutboxMessage>` bieżącego kontekstu; `EventTypeRegistry.Resolve(string type) : Type` mapuje nazwę na typ z `Materials.Contracts`.
- Produces — kontrakty Katalogu w `Materials.Contracts` (każdy zaczyna się od `Guid EventId, DateTimeOffset OccurredAt`): `ContentPublished(ContentId, Slug, VersionId, Language, ContentType, Experiences[], Tags[], IsMajorChange)`, `ContentWithdrawn(ContentId, Slug, VersionId, Language)`, oraz analogiczne `CoursePublished`, `CourseWithdrawn` z `CourseId`.
- Produces — tabele schematu `catalog` (prefiks jest też prefiksem kolumn; prefiks kończący się na `x` oznacza tabelę główną):

| Encja | Tabela | Encja | Tabela |
|---|---|---|---|
| `Content` | `contx_content` | `ContentVersionMedia` | `cvmed_content_version_media` |
| `ContentVersion` | `covex_content_version` | `Course` | `courx_course` |
| `ContentVersionExperience` | `cvexp_content_version_experience` | `CourseVersion` | `cuvex_course_version` |
| `ContentVersionTag` | `cvtag_content_version_tag` | `CourseVersionExperience` | `cuexp_course_version_experience` |
| `Tag` | `tagxx_tag` | `CourseVersionTag` | `cutag_course_version_tag` |
| `Term` | `termx_term` | `CourseModule` | `cumod_course_module` |
| `Person` | `persx_person` | `Lesson` | `lesso_lesson` |
| `ContentVersionPerson` | `cvper_content_version_person` | `WorkflowLog` | `wflog_workflow_log` |
| `ContentVersionSource` | `cvsrc_content_version_source` | `OutboxMessage` | `coutb_outbox_message` |
| `ContentVersionFollowUp` | `cvfol_content_version_follow_up` | `Experience` | `exper_experience` |
| `ContentVersionReference` | `cvref_content_version_reference` | `Language` | `langu_language` |

  Przykład: `covex_content_version` ma `covex_id` (PK `PK_covex_content_version`), `contx_id` (FK `FK_covex_contx_id`, indeks `IX_covex_contx_id`), `covex_language`, `covex_version_no`, `covex_state`, `covex_body_markdown`, `covex_row_version`, a wersja źródłowa tłumaczenia to `covex_id_source` (FK `FK_covex_covex_id_source`). Jedna opublikowana wersja na materiał i język: `UQ_covex_contx_id_covex_language_published` z filtrem `covex_state = 'published'`. `WorkflowLog` wskazuje wersję materiału albo kursu kolumnami własnymi `wflog_version_id` i `wflog_subject_kind` (`content|course`), bez klucza obcego.

- [ ] **Step 1:** Testy (mają nie przejść): migracja zakłada wszystkie tabele w schemacie `catalog`; druga wersja `published` dla tego samego `ContentId` + `Language` rzuca `DbUpdateException` (indeks unikalny filtrowany `State = 'published'`), a dla innego języka przechodzi; `Slug` unikalny; `(ContentId, Language, VersionNo)` unikalne; `(Code, Language)` unikalne w `Tag`, `Person`, `Term`; zapis wersji ze starym `RowVersion` rzuca `DbUpdateConcurrencyException`; po migracji słowniki zawierają wpisy z D8; w modelu EF nie ma żadnego klucza obcego wskazującego poza schemat `catalog`.
- [ ] **Step 1b:** `NamingConventionTests` (teoria po obu kontekstach; dla Aktywności zacznie działać w Task 11) czyta model EF i sprawdza dla każdej encji: schemat jawny; tabela pasuje do `^[a-z][a-z0-9]{4}_[a-z0-9_]+$`; prefiks unikalny w całym serwisie; każda kolumna pasuje do `^[a-z_][a-z0-9_]*$` i — jeśli nie jest kolumną klucza obcego — zaczyna się od prefiksu tabeli; klucz główny to jedna kolumna `<prefiks>_id` o nazwie `PK_<tabela>`; kolumna klucza obcego zaczyna się od nazwy kolumny docelowej, a constraint od `FK_<prefiks>_`; każdy indeks nazywa się `IX_<prefiks>_…` albo (unikalny) `UQ_<prefiks>_…`; żadna nazwa tabeli, kolumny, klucza ani indeksu nie pochodzi z konwencji EF (`ConfigurationSource.Explicit`). Test ma nie przejść na modelu z domyślnymi nazwami.
- [ ] **Step 2:** `dotnet test --filter "SchemaTests|NamingConventionTests"` — FAIL.
- [ ] **Step 3:** Zaimplementuj encje, konfiguracje i migrację `InitialCatalog` (`dotnet ef migrations add InitialCatalog -p src/Materials.Catalog -s src/Materials.Api -c CatalogDbContext`). Globalny filtr zapytań `IsDeleted == false` na `Content`, `Course`, `Term`. `Tag`, `Person`, `Term`: wiersz na kod i język. `CourseVersion` ma te same pola obiegu i metadanych co `ContentVersion`, bez pól treści i ukończenia.
- [ ] **Step 4:** `dotnet test --filter "SchemaTests|NamingConventionTests"` — PASS.
- [ ] **Step 5:** Commit: `feat(catalog): data model, migration, dictionaries`.

---

### Task 5: Katalog — zapis wersji i edycja danych redakcyjnych

**Files:**
- Create: `src/Materials.Catalog/Versions/ContentVersionService.cs`, `Versions/SaveVersionCommand.cs`, `Versions/SaveResult.cs`, `Dictionaries/TagService.cs`, `PersonService.cs`, `TermService.cs`, `DictionaryService.cs`
- Create: `src/Materials.Api/Endpoints/AdminContentEndpoints.cs`, `AdminDictionaryEndpoints.cs`, `Auth/Policies.cs`
- Test: `tests/Materials.IntegrationTests/Catalog/SaveVersionTests.cs`, `DictionaryTests.cs`

**Interfaces:**
- Consumes: `MarkupProcessor.Process` (Task 2–3), encje (Task 4).
- Produces — endpointy (wszystkie pod politykami ról z D5):
  - `POST /admin/contents` `{slug, type}` → 201 `{id}`; slug wg `^[a-z0-9-]+$`, zajęty → 409.
  - `POST /admin/contents/{id}/versions` `{language, fromVersionId?}` → 201; tworzy szkic z `VersionNo = max+1` w tym języku. Z `fromVersionId` w tym samym języku — kopia wszystkiego; w innym języku — tłumaczenie: `SourceVersionId = fromVersionId`, skopiowane experience, tagi, warunki ukończenia, „co dalej”, osoby, bibliografia i treść.
  - `PUT /admin/versions/{versionId}` — ciało `SaveVersionCommand`; nagłówek `If-Match` z `rowVersion` (base64) obowiązkowy. → 200 `{rowVersion, bodyMarkdown, isStale}`.
  - `GET /admin/versions/{versionId}` → wszystkie pola wersji łącznie z `bodyMarkdown`, `references`, `mediaCodes`, `rowVersion`, `isStale` (D7).
  - `GET /admin/contents?state&language&q&cursor&limit`, `GET /admin/contents/{id}` (z listą wersji).
  - CRUD: `/admin/tags/{code}/{language}`, `/admin/persons/{code}/{language}`, `/admin/terms/{code}/{language}` (PUT tworzy lub nadpisuje, DELETE — termin miękko), `/admin/experiences/{code}`, `/admin/languages/{code}`.

```csharp
public sealed record SaveVersionCommand(
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    DateOnly? ReviewDueAt, bool IsMajorChange,
    int? CompletionPercent, int? CompletionMinSec,
    string? MinAppVersion, bool AllowOffline, long? OfflineSizeBytes,
    string BodyMarkdown,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags,
    IReadOnlyList<PersonRef> Persons,        // (PersonCode, Role)  — kolejność = Order
    IReadOnlyList<SourceItem> Sources,       // (Code, Text, Url?, Doi?)
    IReadOnlyList<FollowUpItem> FollowUps);  // (Kind, Code, Label, Role?, RequiredForCompletion)
```

- [ ] **Step 1:** Testy (mają nie przejść):
  - Zapis `sample.md` (po założeniu terminu `melatonina`, materiałów `rytm-dobowy` i `drzemki`, źródła `z1`) → 200; w bazie `BodyJson`, `BodyText`, `BodyFormatVersion = 1`, `BodySchemaVersion = 1`; `ContentVersionMedia` ma 6 wierszy; `ContentVersionReference` zawiera `(quiz, sen-quiz-1, placement=body, role=checks)`, `(content, drzemki, body)`, `(term, melatonina, body)`.
  - „Co dalej” `(exercise, cw-1, "Zrób ćwiczenie")` bez roli → odwołanie `placement=follow_up, role=suggests`; quiz bez roli → `checks`. Ponowny zapis bez tej pozycji usuwa odwołanie (spis jest przeliczany w całości).
  - `RequiredForCompletion = true` dozwolone tylko dla `kind=quiz`; inaczej 422.
  - Błędy 422 z kodem i linią: błąd składni z Task 2; `term:nieznany` (brak terminu w języku wersji) → `unknown_term`; `content:nieznany` → `unknown_content`; `cite:x` bez źródła `x` w komendzie → `unknown_source`; nieznany kod experience, tagu (w języku wersji), osoby → `unknown_experience` / `unknown_tag` / `unknown_person`. Po 422 w bazie nic się nie zmienia.
  - Kod medium `media:nie-ma-takiego` o poprawnej składni → zapis przechodzi (D3).
  - Treść bez id → odpowiedź i baza zawierają markdown z dopisanymi id.
  - `CompletionPercent` spoza 1–100 lub `CompletionMinSec < 0` → 422.
  - **Review Focus 3:** dwa `PUT` z tym samym `If-Match` → pierwszy 200, drugi 409; brak `If-Match` → 428.
  - `PUT` na wersji w stanie innym niż `draft` → 409 `version_not_editable`.
  - Rola `reviewer` na `PUT /admin/versions/{id}` → 403; token czytelnika na `/admin/*` → 403.
- [ ] **Step 2:** `dotnet test --filter "SaveVersionTests|DictionaryTests"` — FAIL.
- [ ] **Step 3:** Zaimplementuj `ContentVersionService.SaveAsync(Guid versionId, byte[] rowVersion, SaveVersionCommand cmd, string userId, CancellationToken ct) : Task<SaveResult>`; jedna transakcja; kolekcje podrzędne wersji zastępowane w całości.
- [ ] **Step 4:** `dotnet test --filter "SaveVersionTests|DictionaryTests"` — PASS.
- [ ] **Step 5:** Commit: `feat(catalog): version save pipeline and editorial data`.

---

### Task 6: Katalog — obieg, publikacja, wycofanie, usuwanie

**Files:**
- Create: `src/Materials.Catalog/Workflow/WorkflowService.cs`, `Workflow/Transitions.cs`, `Workflow/PublishGuards.cs`
- Create: `src/Materials.Api/Endpoints/AdminWorkflowEndpoints.cs`
- Test: `tests/Materials.IntegrationTests/Catalog/WorkflowTests.cs`

**Interfaces:**
- Consumes: Task 4–5.
- Produces:
  - `POST /admin/versions/{id}/transitions` `{to, comment?}` → 200. Dozwolone przejścia i role: `draft→in_review` (author, editor, operator); `in_review→approved` i `in_review→draft` (reviewer, operator; odrzucenie wymaga `comment`, który trafia do `ReviewComment`); `approved→published`, `approved→draft`, `published→withdrawn` (editor, operator). Inne → 409 `invalid_transition`; zła rola → 403.
  - `GET /admin/versions/{id}/workflow-log`.
  - `GET /admin/review-due?before=YYYY-MM-DD&cursor&limit` — opublikowane wersje z `ReviewDueAt <= before`, rosnąco po terminie.
  - `GET /admin/versions/compare?left={id}&right={id}` → `{left, right}` (pełne wersje z markdownem; obie muszą należeć do tego samego materiału, inaczej 400).
  - `DELETE /admin/contents/{id}` (operator) → 204; miękkie.
  - `WorkflowService.TransitionAsync(Guid versionId, VersionState to, string? comment, string userId, string role, CancellationToken ct)`.

- [ ] **Step 1:** Testy (mają nie przejść):
  - Pełna ścieżka `draft→in_review→approved→published` zapisuje 3 wiersze `WorkflowLog` (kto, kiedy, z, do) i ustawia `PublishedAt`.
  - Publikacja zapisuje `ContentPublished` w `catalog.OutboxMessage` w tej samej transakcji (ładunek zawiera język, experience, tagi, `isMajorChange`); wycofanie zapisuje `ContentWithdrawn`.
  - Publikacja drugiej wersji w tym samym języku: poprzednia przechodzi do `withdrawn` z komentarzem `superseded`, w outboxie jest jedno `ContentPublished` i zero `ContentWithdrawn` (D6). Publikacja po angielsku nie rusza wersji polskiej.
  - Blokady publikacji (409 z kodem): brak warunku ukończenia — ani `CompletionPercent`, ani odwołania z `RequiredForCompletion` → `completion_condition_required`; brak experience → `experience_required`.
  - **Review Focus 3:** dwie równoległe publikacje dwóch zatwierdzonych wersji tego samego materiału i języka (`Task.WhenAll`) → jedna 200, druga 409; w bazie dokładnie jedna `published`.
  - `isStale`: tłumaczenie `en` utworzone z `pl` v1; publikacja `pl` v2 z `IsMajorChange = true` → `GET /admin/versions/{en}` ma `isStale = true`; przy `IsMajorChange = false` → `false`.
  - Usunięcie materiału z odwołaniem `(quiz, checks)` → 409 `quiz_reference_exists` z listą kodów (D11); bez takiego odwołania → 204, opublikowane wersje przechodzą do `withdrawn`, wychodzi `ContentWithdrawn` na każdy opublikowany język, materiał znika z `GET /admin/contents`.
  - `review-due` zwraca tylko opublikowane wersje po terminie.
- [ ] **Step 2:** `dotnet test --filter WorkflowTests` — FAIL.
- [ ] **Step 3:** Zaimplementuj. Wyścig publikacji łap po naruszeniu indeksu unikalnego (`DbUpdateException` z numerem błędu SQL 2601/2627) i zamieniaj na 409.
- [ ] **Step 4:** `dotnet test --filter WorkflowTests` — PASS.
- [ ] **Step 5:** Commit: `feat(catalog): editorial workflow, publish, withdraw, soft delete`.

---

### Task 7: Katalog — kursy

**Files:**
- Create: `src/Materials.Catalog/Courses/CourseService.cs`, `Courses/SaveCourseVersionCommand.cs`
- Create: `src/Materials.Api/Endpoints/AdminCourseEndpoints.cs`
- Modify: `src/Materials.Catalog/Workflow/WorkflowService.cs` (obsługa `CourseVersion` tymi samymi przejściami)
- Test: `tests/Materials.IntegrationTests/Catalog/CourseTests.cs`

**Interfaces:**
- Produces: `POST /admin/courses` `{slug}`; `POST /admin/courses/{id}/versions` `{language, fromVersionId?}`; `PUT /admin/course-versions/{id}` (`If-Match`) z `SaveCourseVersionCommand(Title, Summary?, DurationSec?, Level?, AgeBand?, ReviewDueAt?, IsMajorChange, Experiences[], Tags[], Modules[])`, gdzie `Modules` = `(Title, Lessons[])`, `Lessons` = lista `ContentId` — kolejność tablic to `Order`; `GET /admin/course-versions/{id}`; `POST /admin/course-versions/{id}/transitions`; `DELETE /admin/courses/{id}`.
- Produces: `Lesson.Id` (Guid) stabilne między zapisami tej samej wersji, gdy `(moduł, ContentId)` się nie zmienia — Aktywność przechowuje `LastLessonId`.

- [ ] **Step 1:** Testy (mają nie przejść): zapis kursu z 2 modułami i 3 lekcjami zachowuje kolejność; lekcja wskazująca nieistniejący lub usunięty materiał → 422 `unknown_content`; ten sam materiał dwa razy w kursie → 422 `duplicate_lesson`; kurs bez lekcji nie da się opublikować → 409 `lessons_required`; publikacja kursu `en`, gdy jedna lekcja nie ma opublikowanej wersji `en` → 409 `lesson_not_published` z listą `contentId`; po opublikowaniu brakującej lekcji publikacja przechodzi i wychodzi `CoursePublished`; równoczesny zapis → 409.
- [ ] **Step 2:** `dotnet test --filter CourseTests` — FAIL.
- [ ] **Step 3:** Zaimplementuj.
- [ ] **Step 4:** `dotnet test --filter CourseTests` — PASS.
- [ ] **Step 5:** Commit: `feat(catalog): courses`.

---

### Task 8: API czytelnika — listy, szczegóły, odwołania, synchronizacja, offline

**Files:**
- Create: `src/Materials.Shared/Paging/Cursor.cs`, `src/Materials.Api/Auth/RequestContext.cs` (experience + język + userId z żądania)
- Create: `src/Materials.Catalog/Reading/ContentReadService.cs`, `CourseReadService.cs`, `ReferenceQueryService.cs`, `SyncService.cs`, `Reading/Dtos.cs`
- Create: `src/Materials.Api/Endpoints/ReaderContentEndpoints.cs`, `ReaderCourseEndpoints.cs`, `ReferenceEndpoints.cs`
- Test: `tests/Materials.IntegrationTests/Reader/ContentReadTests.cs`, `CourseReadTests.cs`, `ReferenceQueryTests.cs`, `SyncTests.cs`

**Interfaces:**
- Produces — endpointy (token z claimem `experience`, nagłówek `Accept-Language`):
  - `GET /v1/contents?type&tag&level&ageBand&sort=newest|title&cursor&limit` → `{items: ContentSummary[], nextCursor}`; `limit` domyślnie 20, maks. 50.
  - `GET /v1/contents/{slug}` → `ContentDetail`; nagłówek `ETag`; `If-None-Match` → 304.
  - `POST /v1/contents/batch` `{slugs?: string[], ids?: Guid[]}` (łącznie do 100) → `ContentSummary[]`; nieznane i niewidoczne pomijane.
  - `GET /v1/courses?tag&level&ageBand&sort&cursor&limit`, `GET /v1/courses/{slug}` → moduły i lekcje (`lessonId`, `ContentSummary`).
  - `GET /v1/sync?since={token}` → `{changed: ContentSummary[], removed: Guid[], next: token}`; bez `since` — pełny stan.
  - `GET /v1/contents/{slug}/offline` → `{content: ContentDetail, mediaCodes: string[], sizeBytes}`; gdy `AllowOffline = false` → 409 `offline_not_allowed`.
  - `GET /v1/references?kind&code&role?` → opublikowane materiały wskazujące kod, w experience i języku żądania.
  - `GET /admin/where-used?kind=quiz|exercise|test|tool|content|term|media&code=` → wersje (dowolny stan, wszystkie języki i experience) z `contentId, slug, versionId, language, state, placement`.
- Produces — DTO:

```csharp
public sealed record ContentSummary(Guid Id, string Slug, string Type, Guid VersionId, string Language,
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    IReadOnlyList<TagDto> Tags, DateTimeOffset PublishedAt, string? MinAppVersion, bool AllowOffline);
public sealed record ContentDetail(ContentSummary Summary, int BodySchemaVersion, JsonElement Body,
    IReadOnlyList<PersonDto> Persons, IReadOnlyList<SourceDto> Sources, IReadOnlyList<FollowUpDto> FollowUps,
    IReadOnlyList<TermDto> Terms, CompletionDto Completion, IReadOnlyList<string> MediaCodes);
public sealed record CompletionDto(int? Percent, int? MinSec, IReadOnlyList<string> RequiredQuizCodes);
```

- Produces dla Task 12: `ContentReadService.GetSummariesByIdsAsync(IReadOnlyCollection<Guid> ids, string experience, string language, CancellationToken ct) : Task<IReadOnlyDictionary<Guid, ContentSummary>>` oraz `Cursor.Encode/Decode` (base64url z JSON `{k, id}`; nieczytelny kursor → 400).

- [ ] **Step 1:** Testy (mają nie przejść):
  - **Review Focus 4:** materiał przypisany tylko do `fizjo` jest dla tokenu `mental` nieobecny na liście, 404 w szczegółach, pominięty w `batch`, nieobecny w `references` i `sync`. To samo dla materiału opublikowanego tylko po polsku przy `Accept-Language: en`. Szkic, wersja wycofana i materiał usunięty — niewidoczne.
  - Lista: każdy filtr z osobna i razem; przejście kursorem przez 45 pozycji przy `limit=20` daje 20+20+5 bez powtórzeń i braków, także gdy w trakcie publikowany jest nowy materiał.
  - `sort=title` po polsku ustawia `Łabędź` między `Kot` a `Mysz`, a `Ściana` między `Sowa` a `Tygrys` (collation ze słownika języków).
  - Szczegóły: `Body` to zapisany `BodyJson`; odpowiedź nie zawiera pola z markdownem; osoby i tagi mają nazwy w języku żądania; `Terms` zawiera definicje dokładnie tych pojęć, które są w spisie odwołań wersji; `Completion.RequiredQuizCodes` z odwołań `RequiredForCompletion`.
  - ETag: drugie żądanie z `If-None-Match` → 304 bez ciała; po publikacji nowej wersji albo zmianie definicji użytego pojęcia → 200 z nowym ETagiem.
  - `sync`: po `since` zwraca materiał opublikowany później w `changed`, wycofany lub usunięty później w `removed`, niezmienione pomija; `next` użyty od razu zwraca puste listy.
  - `references?kind=quiz&code=sen-quiz-1&role=checks` zwraca materiał z osadzonym quizem; z `role=suggests` — nie.
  - `where-used?kind=media&code=fazy-snu` korzysta z `ContentVersionMedia` i zwraca też szkice.
  - Brak `Accept-Language` → 400; token bez claimu `experience` na `/v1/*` → 403.
- [ ] **Step 2:** `dotnet test --filter "FullyQualifiedName~Reader"` — FAIL.
- [ ] **Step 3:** Zaimplementuj. ETag = pierwsze 16 bajtów SHA-256 z serializowanej odpowiedzi, hex w cudzysłowie. Sortowanie po tytule: `EF.Functions.Collate` wymaga stałej, więc zapytanie z collation ze słownika buduj przez `FromSqlInterpolated`/`FromSqlRaw` po sprawdzeniu nazwy collation wzorcem `^[A-Za-z0-9_]+$`. Token `sync` = kursor z czasem serwera bazy; czas wycofania bierz z `WorkflowLog.At`, usunięcia z `Content.UpdatedAt`.
- [ ] **Step 4:** `dotnet test --filter "FullyQualifiedName~Reader"` — PASS.
- [ ] **Step 5:** Commit: `feat(api): reader catalog endpoints`.

---

### Task 9: Dispatcher outboxa

**Files:**
- Create: `src/Materials.Shared/Outbox/IEventTransport.cs`, `IEventSubscriber.cs`
- Create: `src/Materials.Api/Outbox/OutboxDispatcher.cs` (`BackgroundService`), `Outbox/OutboxOptions.cs`, `Outbox/NullEventTransport.cs` (rejestrowany, gdy `Events:Transport = none`; używany w testach i lokalnie)
- Test: `tests/Materials.IntegrationTests/Outbox/OutboxDispatcherTests.cs`

**Interfaces:**
- Produces:

```csharp
public interface IEventTransport { Task PublishAsync(Guid messageId, object message, CancellationToken ct); }
public interface IEventSubscriber   // odbiorcy w tym samym procesie (indeksowanie wyszukiwania)
{
    bool Handles(Type messageType);
    Task HandleAsync(object message, CancellationToken ct);
}
// message to rekord z Materials.Contracts odtworzony z OutboxMessage przez EventTypeRegistry;
// messageId to OutboxMessage.Id.
```

- Produces: `OutboxDispatcher.DispatchOnceAsync(CancellationToken ct) : Task<int>` — przetwarza partię (`Outbox:BatchSize`, domyślnie 100) z obu kontekstów w kolejności `CreatedAt`; publiczne, żeby testy nie czekały na timer (`Outbox:PollInterval`, domyślnie 2 s).

- [ ] **Step 1:** Testy (mają nie przejść): wiadomość jest dostarczana do transportu i do każdego pasującego subskrybenta, potem dostaje `SentAt`; wiadomości z jednego kontekstu wychodzą w kolejności `CreatedAt`; **Review Focus 5:** gdy transport albo subskrybent rzuca wyjątek, `SentAt` zostaje `NULL`, kolejne wiadomości tego kontekstu czekają (kolejność zachowana), a następne `DispatchOnceAsync` po ustąpieniu błędu dostarcza zaległe; dwa równoległe `DispatchOnceAsync` nie dostarczają tej samej wiadomości dwa razy (blokada wierszy `UPDLOCK, READPAST`).
- [ ] **Step 2:** `dotnet test --filter OutboxDispatcherTests` — FAIL.
- [ ] **Step 3:** Zaimplementuj. Dostarczanie jest „co najmniej raz” — subskrybenci muszą być idempotentni (indeksowanie jest).
- [ ] **Step 4:** `dotnet test --filter OutboxDispatcherTests` — PASS.
- [ ] **Step 5:** Commit: `feat(outbox): dispatcher with in-process subscribers`.

---

### Task 10: Wyszukiwanie

**Files:**
- Create: `src/Materials.Search/ISearchIndex.cs`, `SearchDocument.cs`, `SearchQuery.cs`, `SearchResult.cs`, `MeilisearchIndex.cs`, `MeilisearchOptions.cs`
- Create: `src/Materials.Search/Lemmas/ILemmatizer.cs`, `Lemmas/LemmatizerRegistry.cs`, `Lemmas/MorfologikPolishLemmatizer.cs`, `Lemmas/SnippetBuilder.cs`
- Create: `src/Materials.Api/Search/SearchIndexingSubscriber.cs`, `src/Materials.Api/Endpoints/SearchEndpoints.cs`
- Test: `tests/Materials.IntegrationTests/Search/SearchTests.cs`, `tests/Materials.IntegrationTests/Search/LemmatizerTests.cs`

**Interfaces:**
- Consumes: `IEventSubscriber` (Task 9), `ContentReadService` (Task 8), zdarzenia `ContentPublished`/`ContentWithdrawn`.
- Produces:

```csharp
public interface ISearchIndex
{
    Task<SearchResult> SearchAsync(SearchQuery query, CancellationToken ct);
    Task IndexAsync(SearchDocument document, CancellationToken ct);
    Task RemoveAsync(Guid contentId, string language, CancellationToken ct);
}
public sealed record SearchDocument(Guid ContentId, string Language, string Slug, string Type, string Title,
    string? Summary, IReadOnlyList<string> TagNames, IReadOnlyList<string> TagCodes, string BodyText,
    IReadOnlyList<string> Experiences, string? Level, string? AgeBand, long PublishedAtUnix);
public sealed record SearchQuery(string Text, string Language, string Experience, string? Type, string? Tag,
    string? Level, string? AgeBand, int Limit, int Offset, bool SuggestOnly);
public sealed record SearchHit(Guid ContentId, string Slug, string Title, string? Snippet); // Snippet z <em>…</em>
public sealed record SearchResult(IReadOnlyList<SearchHit> Hits, int? NextOffset);
```

- Produces: `GET /v1/search?q&type&tag&level&ageBand&cursor&limit` → `{items: [{content: ContentSummary, snippet}], nextCursor}`; `GET /v1/search/suggest?q` → do 5 `{slug, title}`.
- Indeks na język: `contents_{language}`, klucz główny `contentId`. `searchableAttributes` w kolejności `title, titleLemmas, summary, tagNames, bodyText, bodyLemmas`; `filterableAttributes`: `experiences, type, tagCodes, level, ageBand`. Ustawienia indeksu zakładane leniwie przy pierwszym użyciu języka.
- Odmiana (D14) — w całości wewnątrz `Materials.Search`, `SearchDocument` i `ISearchIndex` się nie zmieniają:

```csharp
public interface ILemmatizer
{
    IReadOnlyList<string> Lemmas(string word);   // formy podstawowe, małymi literami; puste = słowo nieznane
}
public sealed class LemmatizerRegistry { public ILemmatizer? For(string language); }   // "pl" → Morfologik, reszta → null
```

  - Indeksowanie: `titleLemmas` i `bodyLemmas` to tekst, w którym każde słowo zastąpiono wszystkimi jego lematami (słowo nieznane zostaje bez zmian). Dla języka bez lematyzatora pól nie ma.
  - Zapytanie: dwa zapytania w jednym wywołaniu multi-search z federacją — oryginalny tekst oraz tekst, w którym każde słowo poza ostatnim (może być niedokończone) zastąpiono jego pierwszym lematem w kolejności alfabetycznej; wyniki scalone bez powtórzeń. Dla języka bez lematyzatora — jedno zapytanie.
  - Fragment: przycięcie z podświetleniem z Meilisearch, jeśli zawiera `<em>`; w przeciwnym razie `SnippetBuilder.Build(string bodyText, IReadOnlyCollection<string> queryLemmas, ILemmatizer lemmatizer, int maxLength = 160) : string?` znajduje pierwsze słowo treści, którego lemat jest wśród lematów zapytania, i otacza je `<em>`.

- [ ] **Step 1:** Testy (mają nie przejść), po opublikowaniu przez API i `DispatchOnceAsync`:
  - `zolw` znajduje materiał z „żółw” w treści; `bezsenosc` znajduje „bezsenność”; `bezsen` (prefiks) znajduje „bezsenność”.
  - `LemmatizerTests` (bez kontenerów): `Lemmas("psa")` zawiera `pies`; `snu` → `sen`; `ręce` → `ręka`; `dzieci` → `dziecko`; `ludzie` → `człowiek`; `bezsennością` → `bezsenność`; `PSA` → `pies` (wielkość liter); słowo nieznane (`xyzabc`) → pusta lista; `LemmatizerRegistry.For("en")` → `null`.
  - D14, `[Theory]` — zapytanie w lewej kolumnie znajduje materiał, w którego treści jest tylko forma z prawej, i odwrotnie: `snu ↔ sen`, `psa ↔ pies`, `ręce ↔ ręka`, `dzieci ↔ dziecko`, `ludzie ↔ człowiek`, `lekarzem ↔ lekarz`, `ćwiczeń ↔ ćwiczenie`, `bólu ↔ ból`, `stresem ↔ stres`, `bezsennością ↔ bezsenność`. Wszystkie muszą przejść; nie dodawaj synonimów ani nie osłabiaj asercji.
  - Fragment dla zapytania `psa` w materiale ze słowem „pies” ma `<em>pies</em>`.
  - Zapytanie wielowyrazowe `bóle głowy` znajduje materiał z „ból głowy”; niedokończone ostatnie słowo `ból gło` też.
  - Literówka w formie odmienionej (`bezsenosci`) nadal znajduje „bezsenność”.
  - Materiał angielski jest indeksowany i znajdowany bez pól lematów (brak wyjątku dla języka bez lematyzatora).
  - Trafienie w tytule jest przed trafieniem tylko w treści.
  - `snippet` zawiera dopasowane słowo w `<em>` i nie zawiera `:::`, `{#` ani kodów.
  - `suggest?q=bez` zwraca tytuły zaczynające się od / zawierające słowo na „bez…”, maks. 5.
  - **Review Focus 4:** wynik nie zawiera materiałów spoza experience z tokenu; zapytanie z `Accept-Language: en` nie zwraca materiałów tylko polskich.
  - Wycofanie → po `DispatchOnceAsync` materiał znika z wyników. Ponowna publikacja nowej wersji podmienia dokument (jeden wynik, nowy tytuł).
  - **Review Focus 5:** przy zatrzymanym kontenerze Meilisearch publikacja zwraca 200, `DispatchOnceAsync` zostawia wiadomość niewysłaną; po starcie kontenera kolejne wywołanie indeksuje materiał. `GET /v1/search` przy niedostępnym silniku → 503.
  - Znaki specjalne w `q` (`"`, `'`, `:`) i `q` puste lub dłuższe niż 200 znaków → 400 albo pusty wynik, nigdy 500.
- [ ] **Step 2:** `dotnet test --filter "SearchTests|LemmatizerTests"` — FAIL.
- [ ] **Step 3:** Zaimplementuj. `SearchIndexingSubscriber` po `ContentPublished` czyta opublikowaną wersję z Katalogu i buduje `SearchDocument`; wartości filtrów przekazuj do Meilisearch jako cytowane literały, nigdy przez sklejanie surowego wejścia. Endpoint dociąga `ContentSummary` przez `GetSummariesByIdsAsync` i pomija trafienia, których Katalog już nie widzi.
- [ ] **Step 4:** `dotnet test --filter "SearchTests|LemmatizerTests"` — PASS.
- [ ] **Step 5:** Commit: `feat(search): meilisearch index behind ISearchIndex`.

---

### Task 11: Aktywność — model i przyjmowanie zdarzeń klienta

**Files:**
- Create: `src/Materials.Activity/Entities/*.cs` (wg tabeli „schemat activity” + `UserContentPosition` z D9, `UserQuizCompletion` z D10), `ActivityDbContext.cs`, `Configurations/*.cs`, `Migrations/`
- Create: `src/Materials.Activity/Ingest/ClientEvent.cs`, `Ingest/ClientEventProcessor.cs`, `Ports/ICatalogFacts.cs`
- Create: `src/Materials.Api/Composition/CatalogFacts.cs` (implementacja portu nad `CatalogDbContext`), `src/Materials.Api/Endpoints/ActivityEndpoints.cs`
- Test: `tests/Materials.IntegrationTests/Activity/ClientEventTests.cs`

**Interfaces:**
- Produces — port, którym Aktywność pyta o fakty z Katalogu (implementuje go host):

```csharp
public interface ICatalogFacts
{
    Task<VersionFacts?> GetVersionAsync(Guid versionId, CancellationToken ct);   // null: nie istnieje / nieopublikowana
    Task<CourseFacts?> GetCourseVersionAsync(Guid courseVersionId, CancellationToken ct);
    Task<IReadOnlyList<Guid>> GetPublishedCourseIdsContainingAsync(Guid contentId, CancellationToken ct);
}
public sealed record VersionFacts(Guid ContentId, Guid VersionId, string Language, int? CompletionPercent,
    int? CompletionMinSec, IReadOnlyList<string> RequiredQuizCodes, IReadOnlyList<ChecklistItemRef> ChecklistItems);
public sealed record CourseFacts(Guid CourseId, Guid CourseVersionId, string Language,
    IReadOnlyList<LessonFact> Lessons);   // LessonFact(Guid LessonId, Guid ContentId)
```

(`ChecklistItemRef` w Aktywności to własny rekord `(BlockId, ItemId)` — Aktywność nie referuje `Materials.Markup`.)

- Produces: `POST /v1/me/events` `{events: ClientEvent[]}` (maks. 200) → 200 `{results: [{clientEventId, status}]}`, `status` = `applied|duplicate|ignored`. To jedyna droga zapisu Aktywności, także online (partia z jednym zdarzeniem).

```csharp
public sealed record ClientEvent(Guid ClientEventId, string Type, DateTimeOffset OccurredAt,
    Guid? ContentId, Guid? VersionId, int? ProgressPercent, int? Position, int? TimeSpentSecDelta,
    string? BlockId, string? ItemId, bool? Done, int? Rating,
    Guid? CourseId, Guid? CourseVersionId, Guid? LessonId);
// Type: content_opened | progress | checklist_item | rating | favorite_added | favorite_removed
//       | course_enrolled | lesson_opened
```

- Produces — kontrakty Aktywności w `Materials.Contracts` (wszystkie z `EventId`, `OccurredAt`, `UserId`): `ContentOpened(ContentId, VersionId, Language)`, `ContentCompleted(ContentId, VersionId, Language)`, `FavoriteAdded(ContentId)`, `ContentRated(ContentId, Rating)`, `CourseEnrolled(CourseId, CourseVersionId, Language)`, `CourseCompleted(CourseId, CourseVersionId, Language)`.

- [ ] **Step 1:** Testy (mają nie przejść):
  - Schemat: tabele w `activity`; klucze naturalne jako indeksy unikalne (D16); brak kluczy obcych do `catalog`; `NamingConventionTests` przechodzi dla `ActivityDbContext`. Tabele: `Favorite` → `favor_favorite`, `UserContentState` → `ucsta_user_content_state`, `UserContentPosition` → `ucpos_user_content_position`, `Enrollment` → `enrol_enrollment`, `BlockState` → `blkst_block_state`, `ContentRating` → `crate_content_rating`, `ProcessedClientEvent` → `pcevt_processed_client_event`, `UserQuizCompletion` → `uqcom_user_quiz_completion`, `OutboxMessage` → `aoutb_outbox_message`. Identyfikatory z Katalogu to kolumny własne, np. `favor_content_id`, `favor_user_id`.
  - `content_opened` tworzy `UserContentState` ze `Status = started`, `FirstOpenedAt`, `LastVersionId` i zapisuje `ContentOpened` w `activity.OutboxMessage`; drugie otwarcie nie zmienia `FirstOpenedAt`, zapisuje kolejne `ContentOpened`.
  - `progress` 40% → 80% → 30%: w bazie 80%, `MaxPosition` najwyższe, `TimeSpentSec` = suma delt wszystkich trzech (czas się sumuje, procent i pozycja biorą maksimum). `UserContentPosition` dla języka wersji ma najwyższą pozycję; zdarzenie z wersji `en` tworzy osobny wiersz.
  - **Review Focus 1:** ta sama partia wysłana dwa razy → za drugim razem wszystkie `duplicate`, `TimeSpentSec` bez zmian, w outboxie nic nowego; ten sam `clientEventId` u dwóch użytkowników to dwa różne zdarzenia; zdarzenie z nieznanym `contentId`/`versionId` → `ignored`, reszta partii zastosowana; `progressPercent` 150 lub −1, `rating` 0 lub 6, `timeSpentSecDelta` ujemne lub > 86 400 → `ignored`; `OccurredAt` starsze niż `ClientUpdatedAt` nie cofa `LastActivityAt`.
  - Dwie równoległe partie `progress` dla tego samego użytkownika i materiału → oba zapisy uwzględnione, bez wyjątku (ponowienie przy konflikcie wstawienia).
  - `checklist_item` zapisuje `BlockState`; para `(blockId, itemId)` spoza `ChecklistItems` wersji → `ignored`; odznaczenie (`done=false`) nadpisuje, jeśli `OccurredAt` nowsze.
  - `rating` 1–5 zapisuje lub nadpisuje `ContentRating` i emituje `ContentRated`.
  - `favorite_added` dwa razy (różne `clientEventId`) → jeden wiersz, jedno `FavoriteAdded`; `favorite_removed` usuwa wiersz twardo.
  - Token bez `sub` → 401; partia > 200 → 400.
- [ ] **Step 2:** `dotnet test --filter ClientEventTests` — FAIL.
- [ ] **Step 3:** Zaimplementuj `ClientEventProcessor.ProcessAsync(string userId, IReadOnlyList<ClientEvent> events, CancellationToken ct) : Task<IReadOnlyList<ClientEventResult>>`. Każde zdarzenie w osobnej transakcji razem z wierszem `ProcessedClientEvent` (klucz `(UserId, ClientEventId)`; naruszenie klucza = `duplicate`). Zdarzenia partii stosuj w kolejności `OccurredAt`. Migracja `InitialActivity` z `-c ActivityDbContext`.
- [ ] **Step 4:** `dotnet test --filter ClientEventTests` — PASS.
- [ ] **Step 5:** Commit: `feat(activity): model and client event ingest`.

---

### Task 12: Aktywność — ukończenia, kursy, odczyty, RODO

**Files:**
- Create: `src/Materials.Activity/Completion/CompletionEvaluator.cs`, `Completion/QuizCompletedHandler.cs`, `Courses/EnrollmentService.cs`, `Reading/ActivityReadService.cs`, `Privacy/UserDataEraser.cs`
- Create: `src/Materials.Api/Composition/MyLibraryQueries.cs` (odczyty przekrojowe: Aktywność + Katalog), `src/Materials.Api/Endpoints/MyActivityEndpoints.cs`, `InternalEndpoints.cs`
- Modify: `src/Materials.Activity/Ingest/ClientEventProcessor.cs` (wywołanie ewaluatora po `progress`; obsługa `course_enrolled`, `lesson_opened`)
- Test: `tests/Materials.IntegrationTests/Activity/CompletionTests.cs`, `CourseProgressTests.cs`, `MyLibraryTests.cs`, `ErasureTests.cs`

**Interfaces:**
- Consumes: `ICatalogFacts` (Task 11), `ContentReadService.GetSummariesByIdsAsync` (Task 8).
- Produces:
  - `CompletionEvaluator.EvaluateAsync(string userId, VersionFacts version, DateTimeOffset at, CancellationToken ct) : Task<bool>` — ustawia `Status = completed`, `CompletedAt`, emituje `ContentCompleted` (raz na użytkownika i materiał), potem sprawdza kursy.
  - `QuizCompletedHandler.HandleAsync(string userId, string quizCode, DateTimeOffset completedAt, CancellationToken ct)`.
  - `GET /v1/me/favorites?cursor&limit`, `GET /v1/me/history?status=started|completed&cursor&limit`, `GET /v1/me/continue?limit` (rozpoczęte, nieukończone, najnowsza aktywność pierwsza) → `[{content: ContentSummary, state: ContentStateDto}]`.
  - `GET /v1/me/contents/{contentId}/state` → `ContentStateDto(Status, ProgressPercent, Position /*dla języka żądania*/, TimeSpentSec, CompletedAt, IsFavorite, Rating, ChecklistDone: [{blockId, itemId}])`.
  - `GET /v1/me/courses`, `GET /v1/me/courses/{courseId}` → `{courseId, courseVersionId, lastLessonId, enrolledAt, completedAt, completedLessons, totalLessons, lessons: [{lessonId, contentId, completed}]}`.
  - `DELETE /internal/users/{userId}/data` (scope `materials.internal`) → 204.

- [ ] **Step 1:** Testy (mają nie przejść):
  - Próg czytania `80% / 60 s`: postęp 80% i 30 s → nieukończony; kolejne zdarzenie dobijające do 60 s → `completed`, jedno `ContentCompleted` z językiem wersji; następne zdarzenia `progress` nie emitują go ponownie.
  - Puste `CompletionMinSec` → wystarcza procent. Sam warunek quizu (bez progu): `QuizCompletedHandler` dla wymaganego kodu kończy materiał, jeśli użytkownik ma `UserContentState`; materiał wymagający dwóch quizów kończy się po drugim. Próg + quiz: oba muszą być spełnione, w dowolnej kolejności. `QuizCompleted` dla kodu, którego nikt nie wymaga, tylko zapisuje `UserQuizCompletion`.
  - Ukończenie jest wspólne dla języków: ukończony po polsku → `state` przy `Accept-Language: en` ma `completed`, a `position` z wiersza `en` (albo 0).
  - Kurs: `course_enrolled` tworzy `Enrollment` i emituje `CourseEnrolled` (powtórny zapis nie dubluje); `lesson_opened` ustawia `LastLessonId` (lekcja spoza kursu → `ignored`); ukończenie ostatniej z lekcji ustawia `Enrollment.CompletedAt` i emituje `CourseCompleted` raz; lekcje ukończone przed zapisem na kurs liczą się; ukończenie materiału bez zapisu na kurs nie tworzy `Enrollment`.
  - **Review Focus 4:** ulubione, historia i „kontynuuj” pomijają materiały niewidoczne w experience i języku żądania (wycofane, inne experience, brak wersji językowej), a wiersze Aktywności zostają w bazie; po ponownej publikacji materiał wraca na listę. Stronicowanie kursorem nie zwraca pustych stron w środku, gdy część wierszy jest odfiltrowana.
  - RODO: po `DELETE` żadna tabela `activity` nie ma wierszy z tym `UserId` (asercja iteruje po wszystkich encjach modelu EF z właściwością `UserId`, żeby nowa tabela nie mogła zostać pominięta), niewysłane wiadomości outboxa tego użytkownika są usunięte, dane innego użytkownika nietknięte; token czytelnika → 403.
- [ ] **Step 2:** `dotnet test --filter "CompletionTests|CourseProgressTests|MyLibraryTests|ErasureTests"` — FAIL.
- [ ] **Step 3:** Zaimplementuj. Odczyty przekrojowe: strona identyfikatorów z Aktywności → `GetSummariesByIdsAsync` → dociąganie kolejnych stron, aż zbierze się `limit` widocznych pozycji albo skończą się dane.
- [ ] **Step 4:** `dotnet test --filter "CompletionTests|CourseProgressTests|MyLibraryTests|ErasureTests"` — PASS.
- [ ] **Step 5:** Commit: `feat(activity): completion, courses, library reads, erasure`.

---

### Task 13: Magazyn plików za interfejsem (D15)

**Files:**
- Create: `src/Materials.Storage/IMediaStorage.cs`, `S3MediaStorage.cs`, `S3StorageOptions.cs`, `ServiceCollectionExtensions.cs`
- Test: `tests/Materials.IntegrationTests/Storage/S3MediaStorageTests.cs` (kontener SeaweedFS w trybie S3)

**Interfaces:**
- Produces:

```csharp
public interface IMediaStorage
{
    Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct);
    Task<Uri> GetTemporaryUrlAsync(string key, TimeSpan validFor, UrlPurpose purpose, CancellationToken ct);
    Task DeleteAsync(string key, CancellationToken ct);
}
public enum UrlPurpose { Stream, Download }   // Download ustawia Content-Disposition: attachment
```

- [ ] **Step 1:** Testy (mają nie przejść): wgrany plik da się pobrać zwykłym `HttpClient` spod podpisanego adresu i ma tę samą zawartość; adres jest tylko do odczytu (`PUT` pod ten adres → 403); po upływie `validFor` (2 s) → 403; adres bez podpisu → 403; `Download` zwraca nagłówek `Content-Disposition: attachment`; żądanie z `Range: bytes=0-9` zwraca 206 i 10 bajtów; `DeleteAsync` na nieistniejącym kluczu nie rzuca; adres jest liczony dla `S3StorageOptions.PublicEndpoint`, a nie dla wewnętrznego adresu klienta.
- [ ] **Step 2:** `dotnet test --filter S3MediaStorageTests` — FAIL.
- [ ] **Step 3:** Zaimplementuj na `AWSSDK.S3` (`ForcePathStyle = true`). Projekt nie zawiera typów specyficznych dla Azure; implementacja Azure Blob to później druga klasa tego samego interfejsu.
- [ ] **Step 4:** `dotnet test --filter S3MediaStorageTests` — PASS.
- [ ] **Step 5:** Commit: `feat(storage): IMediaStorage with S3 implementation`.

---

### Task 14: Transport zdarzeń — MassTransit na RabbitMQ (D2, D17)

**Files:**
- Create: `src/Materials.Contracts/QuizCompleted.cs`, `src/Materials.Api/Transport/MassTransitEventTransport.cs`, `Transport/QuizCompletedConsumer.cs`, `Transport/MassTransitSetup.cs`
- Modify: `src/Materials.Api/Program.cs` (wybór transportu po `Events:Transport = none|rabbitmq`), `docker-compose.yml`
- Create: `README.md` (uruchomienie lokalne, konfiguracja, lista endpointów i zdarzeń, decyzje D1–D18)
- Test: `tests/Materials.IntegrationTests/Transport/MassTransitTransportTests.cs` (kontener RabbitMQ)

**Interfaces:**
- Consumes: `IEventTransport` (Task 9), `QuizCompletedHandler` (Task 12), kontrakty z `Materials.Contracts`.
- Produces: `MassTransitEventTransport` publikuje `IPublishEndpoint.Publish(message, message.GetType(), ctx => ctx.MessageId = messageId)`; topologia domyślna MassTransit (exchange na typ wiadomości, nazwa z przestrzeni nazw `Materials.Contracts`). Konsument `QuizCompletedConsumer : IConsumer<QuizCompleted>` na kolejce `materials-quiz-completed`, z ponowieniami (3 próby, odstęp rosnący) i kolejką `_error` dla wiadomości, których nie da się obsłużyć.

```csharp
public sealed record QuizCompleted(Guid EventId, DateTimeOffset CompletedAt, string UserId, string QuizCode,
    Guid? AttemptId = null, decimal? Score = null, string? Language = null);   // D17
```

- [ ] **Step 1:** Testy (mają nie przejść): opublikowanie materiału + `DispatchOnceAsync` → testowy konsument `ContentPublished` dostaje wiadomość z `MessageId` równym id wiersza outboxa i kompletem pól; zatrzymany broker → `PublishAsync` rzuca w skończonym czasie (timeout publikacji), wiadomość zostaje w outboxie i wychodzi po starcie brokera; opublikowany na magistrali `QuizCompleted` kończy materiał wymagający tego quizu; ta sama wiadomość dostarczona dwa razy nie emituje drugiego `ContentCompleted`; `QuizCompleted` bez pól opcjonalnych jest przyjmowany, a z pustym `UserId` lub `QuizCode` trafia do kolejki `_error` i nie zatrzymuje konsumenta.
- [ ] **Step 2:** `dotnet test --filter MassTransitTransportTests` — FAIL.
- [ ] **Step 3:** Zaimplementuj.
- [ ] **Step 4:** `dotnet test` (całość) — PASS. `docker compose up -d` + `dotnet run --project src/Materials.Api` → `GET /health` 200 (sprawdza SQL, RabbitMQ, Meilisearch), migracje obu kontekstów zastosowane.
- [ ] **Step 5:** Commit: `feat(transport): masstransit event transport and quiz consumer`.

---

## Pokrycie specyfikacji

| Sekcja specyfikacji | Zadania |
|---|---|
| Katalog: struktura | 4, 5, 7 |
| Katalog: redakcja i obieg | 5, 6, 7 |
| Katalog: format i walidacja | 2, 3, 5 |
| Katalog: media | 3, 5 (spis plików), 8 (`where-used`, `mediaCodes`), 13 |
| Katalog: powiązania | 3, 5, 8 |
| Katalog: odczyt dla aplikacji | 8, 10 |
| Aktywność: działania użytkownika | 11, 12 |
| Aktywność: ukończenie | 12, 14 (odbiór `QuizCompleted`) |
| Zdarzenia dla innych domen | 4, 6, 9, 11, 12, 14 |
| Funkcje dla panelu | 5, 6, 7, 8 (`where-used`) |
| Wielojęzyczność | 4, 5 (tłumaczenia), 6 (`isStale`), 8 (odczyt, collation), 10, 12 |
| Wymagania mobilne | 3 (`fallbackText`), 8 (kursor, ETag, sync, offline), 11 (kolejka offline) |

**Świadomie poza planem:** ekrany panelu i edytor WYSIWYG; sprawdzanie przy publikacji, czy kody quizów i ćwiczeń istnieją (robi to panel/BFF, serwis udostępnia spis odwołań wersji); rejestr mediów jako serwis, warianty rozmiaru obrazów i adresy do strumieniowania (należą do rejestru; Task 13 dostarcza mu tylko interfejs magazynu); manifesty Kubernetes.
