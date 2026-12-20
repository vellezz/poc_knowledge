# Domena materiałów: specyfikacja do implementacji

> **Uwaga o stanie wdrożenia.** Dokument opisuje domenę, nie układ techniczny. Podział na moduły Katalog i Aktywność (schematy
> `catalog` i `activity`, osobne `DbContext`) jest w kodzie obszarami jednego serwisu z jednym kontekstem zapisu, jednym
> kontekstem odczytu i jednym schematem `materials`; zdarzenia idą przez outbox MassTransit. Aktualny układ: `README.md`,
> `docs/contracts/`.

## Jak korzystać z tego dokumentu

Dokument opisuje domenę materiałów (bazę wiedzy) aplikacji zdrowotnej: serwis domenowy, jego model danych i format treści. Jest kompletnym źródłem wymagań dla tej domeny.

- **Zakres:** serwis materiałów (moduły Katalog i Aktywność), wyszukiwanie, powiązanie z rejestrem mediów oraz funkcje, które serwis udostępnia panelowi redakcyjnemu. Ekrany panelu nie są tu opisane.
- **Poza zakresem:** serwis testów, serwis ćwiczeń, grywalizacja, personalizacja i zalecenia, analityka. Domena zna je tylko przez kody i zdarzenia.
- **Stos:** .NET, MSSQL, Entity Framework, Meilisearch, magazyn plików S3, Azure Blob albo DFS, Vimeo dla wideo.
- **Nazewnictwo:** w formacie treści i w API jednostką treści jest „blok”.
- **Reguły nadrzędne:** serwisy domenowe nie wołają się nawzajem (tylko zdarzenia przez outbox); dane materiałów zmienia wyłącznie panel redakcyjny; experience i języki są słownikami (kody, nie typy wyliczeniowe); markdown jest źródłem prawdy, a parsuje go tylko serwer.

## Opis domeny

Domena materiałów to baza wiedzy aplikacji: tworzy, publikuje i dostarcza treści edukacyjne dla dowolnej liczby experience oraz zapisuje, co użytkownik z nimi zrobił.

Materiałem jest artykuł, nagranie audio, wideo albo kurs złożony z modułów i lekcji. Lekcja nie jest typem materiału: to miejsce materiału w module kursu. Każdy materiał ma wersje, przechodzi obieg redakcyjny z recenzją merytoryczną i jest przypisany do jednego lub wielu experience.

Experience jest w domenie zwykłym kodem ze słownika, a nie stałą w kodzie ani typem wyliczeniowym. Dodanie nowego experience oznacza nowy wpis w słowniku, nowy BFF i przypisanie materiałów w panelu, bez zmian w modelu i bez wdrożenia serwisu materiałów.

Z domeny korzystają trzy grupy:

- **Czytelnik** w aplikacji mobilnej. Aplikacja jest jedna i łączy wszystkie experience, a każde experience ma własny BFF. Czytelnik przegląda, czyta, słucha, ogląda, zapisuje ulubione, kończy materiały i kursy.

- **Redakcja** w panelu webowym: autor treści, recenzent merytoryczny, redaktor i operator. Panel redakcyjny materiałów jest w zakresie tej specyfikacji i jest jedyną drogą zmiany danych.

- **Inne domeny**: grywalizacja, personalizacja i zalecenia odbierają zdarzenia; serwisy testów i ćwiczeń są wskazywane z materiałów przez kod.

Domena dzieli się na dwa moduły. **Katalog** odpowiada za to, co redakcja tworzy i publikuje. **Aktywność** odpowiada za to, co użytkownik zrobił z materiałem. Technicznie to jeden serwis na MSSQL i Entity Framework, z osobnym schematem dla każdego modułu.

## Zakres i granice domeny

Domena materiałów odpowiada za treść do czytania, słuchania i oglądania oraz za to, co użytkownik z nią zrobił. Nie odpowiada za quizy, testy, ćwiczenia ani za dobór treści do osoby.

| Obszar | Gdzie mieszka | Co materiały o nim wiedzą |
|---|---|---|
| Artykuły, kursy, audio, wideo | Materiały, moduł Katalog | Wszystko |
| Ulubione, postęp, ukończenia, oceny | Materiały, moduł Aktywność | Wszystko |
| Quizy i testy | Serwis testów | Tylko rodzaj i kod |
| Ćwiczenia | Serwis ćwiczeń | Tylko rodzaj i kod |
| Profil użytkownika i propozycje treści | Personalizacja i zalecenia | Nic; materiały wysyłają zdarzenia |
| Punkty, serie, odznaki | Grywalizacja | Nic; materiały wysyłają zdarzenia |

Materiał może zawierać blok ćwiczenia lub quizu, ale to, co ten blok realizuje, należy do jego własnej domeny.

## Architektura

Jedna aplikacja mobilna łączy wszystkie experience i rozmawia z BFF-em każdego z nich. Pod BFF-ami stoi serwis materiałów z dwoma modułami, własnym wyszukiwaniem i wspólnym magazynem plików, obok planowanych serwisów testów i ćwiczeń.

```mermaid
flowchart TB
    PAN["Panele administracyjne"] --> ADM["BFF administracyjny<br/>globalny, wiele paneli"]
    APP["Aplikacja mobilna"] --> BM["BFF mental<br/>orkiestrator"]
    APP --> BF["BFF fizjo<br/>orkiestrator"]

    subgraph MAT["Serwis materiałów"]
        KAT["Katalog<br/>schemat catalog"]
        AKT["Aktywność<br/>schemat activity"]
    end

    ADM & BM & BF --- REST{{"REST: experience i język"}}
    REST --> MAT
    REST --> MED["Rejestr mediów<br/>kody, adresy"]
    REST -.-> TST["Serwis testów<br/>w planach"]
    REST -.-> CW["Serwis ćwiczeń<br/>w planach"]
    TST -. "QuizCompleted" .-> MAT

    MAT --> SQL[("MSSQL<br/>dwa konteksty EF")]
    MAT --> MEI["Meilisearch<br/>indeks na język"]
    MED --> MAG[("Magazyn plików<br/>S3, Azure Blob albo DFS")]
    MED --> VIM["Vimeo<br/>wideo, opcjonalnie audio"]
    APP --> MAG
    APP --> VIM

    MAT --> EVT["Zdarzenia: ContentPublished, ContentCompleted, CourseCompleted i inne"]
    EVT --> GRY["Grywalizacja"]
    EVT --> PER["Personalizacja i zalecenia"]
    EVT --> ANA["Analityka"]

    style TST stroke-dasharray: 5 5
    style CW stroke-dasharray: 5 5
```

BFF-y są orkiestratorami: każdy pobiera dane z właściwych serwisów domenowych i odpowiada za to, że odbiorca, czyli aplikacja mobilna, dostaje komplet danych potrzebnych na ekranie. Dla materiału oznacza to pobranie treści, zebranie z niej kodów quizów i ćwiczeń i dociągnięcie ich danych. Serwisy domenowe nie wołają się nawzajem, komunikują się tylko zdarzeniami.

Ścieżka dostępu do mediów ma trzy kroki:

1.  **Wgranie:** redaktor wgrywa plik w panelu, BFF administracyjny przekazuje go do rejestru mediów, a rejestr zapisuje plik w magazynie i zwraca kod. Wideo panel rejestruje tą samą drogą, ale sam plik wysyła prosto do Vimeo.

2.  **Adres:** BFF experience, składając ekran, prosi rejestr mediów o tymczasowe adresy dla kodów plików użytych w materiale.

3.  **Pobranie:** aplikacja mobilna pobiera lub odtwarza plik wprost z magazynu albo z Vimeo, z pominięciem BFF i serwisu materiałów. Wyjątkiem jest DFS (niżej).

### Dlaczego aplikacja pobiera pliki bezpośrednio z magazynu

Aplikacja pobiera pliki wprost z magazynu, bo przesyłanie ich przez BFF obciążałoby serwisy aplikacyjne ruchem, do którego nie są przeznaczone, a kontrolę dostępu da się zachować bez tego.

**Powody**

- **Rodzaj ruchu.** BFF i serwisy domenowe obsługują krótkie żądania z danymi. Wideo i audio to duże pliki, długie połączenia, przewijanie i wznawianie pobierania. Magazyn obiektowy obsługuje to sam.

- **Skalowanie.** Liczba instancji BFF zależy od liczby żądań, a nie od transferu. Jedno oglądane wideo nie zajmuje połączenia ani pamięci BFF.

- **Niezawodność.** Wdrożenie lub awaria BFF nie przerywa odtwarzania ani pobierania, które już trwa.

- **Pobieranie do użytku offline.** Paczka materiału to wiele plików pobieranych naraz; magazyn przyjmuje ten ruch bez udziału serwisów.

- **CDN po migracji.** Adres prowadzący wprost do magazynu można później poprzedzić siecią CDN bez zmian w aplikacji.

**Jak zachowana jest autoryzacja**

- Magazyn nie jest publiczny. Bez ważnego adresu plik jest niedostępny.

- BFF sprawdza, czy użytkownik ma dostęp do materiału, i dopiero wtedy prosi rejestr mediów o adresy jego plików.

- Rejestr wydaje adres podpisany swoimi kluczami: dla jednego pliku, tylko do odczytu, z krótkim czasem ważności (minuty dla obrazów, dłużej dla długich nagrań).

- Magazyn sprawdza podpis i czas ważności przy każdym żądaniu.

- Mechanizm jest ten sam w każdym magazynie: podpisany adres S3 (obsługiwany przez SeaweedFS), SAS w Azure Blob Storage i adres podpisany przez rejestr dla DFS. Adresy filmów wydaje Vimeo, też z czasem ważności.

**Świadomie przyjęte ograniczenia**

- Adres można przekazać innej osobie i plik da się pobrać do czasu wygaśnięcia adresu.

- Dostępu nie da się cofnąć natychmiast, wygasa razem z adresem.

- Magazyn nie wie, który użytkownik pobiera plik. Dziennik powstaje przy wydaniu adresu, w BFF.

Ograniczenia są akceptowalne, bo pliki to treści redakcyjne bez danych osobowych. Gdyby pojawiły się pliki wymagające kontroli przy każdym pobraniu, np. pliki samych użytkowników, pobieranie przejmuje rejestr mediów, który sprawdza token przy każdym żądaniu i przesyła plik z magazynu.

**Wyjątek: DFS.** Udział CIFS/SMB zamontowany do poda nie jest wystawiony na zewnątrz, więc przy tym magazynie plik przechodzi drogą aplikacja → BFF → rejestr mediów → DFS, z obsługą zakresów i bez buforowania. Skutkiem jest połączenie zajęte w BFF i w rejestrze na czas odtwarzania; wdrożenie BFF-a je przerywa.

**Wymóg wdrożeniowy:** interfejs magazynu S3 i Azure Blob musi być dostępny z internetu pod stałym adresem z szyfrowaniem, bo podpis jest liczony dla tego adresu. Magazyn jest jeden na wdrożenie, wybrany w konfiguracji.

**Serwis testów i serwis ćwiczeń są w planach i nie mają jeszcze implementacji.** Domena materiałów musi działać bez nich, więc do czasu ich powstania:

- osadzenia i pozycje „co dalej” wskazujące quiz, test lub ćwiczenie można zapisać w modelu, ale aplikacja ich nie pokaże,

- panel nie sprawdza przy publikacji, czy wskazany kod istnieje,

- jedynym działającym warunkiem ukończenia jest próg czytania; warunek „wymagany quiz” i odbiór `QuizCompleted` czekają na serwis testów,

- kontrakty z tymi serwisami (pobranie danych po kodach, zdarzenia) są opisane tylko od strony materiałów i wymagają potwierdzenia przy ich projektowaniu.

- **Experience** to kontekst przekazywany w tokenie między serwisami.

- **Katalog i Aktywność** mają osobne schematy i osobne `DbContext`, bez kluczy obcych między sobą. Powód: Katalog zmienia tylko redakcja, Aktywność tylko użytkownik, przy zupełnie innej skali zapisów; osobne konteksty uniemożliwiają przypadkowe powiązanie danych użytkownika z treścią i zostawiają otwartą drogę do rozdzielenia bazy. Koszt: zapytania przekrojowe, np. ulubione z tytułami, składa się w kodzie z dwóch odczytów.

- **Panel redakcyjny** jest jedyną drogą zmiany danych materiałów. Korzysta z globalnego BFF administracyjnego, który obsługuje administrację różnych typów danych przez dedykowane panele.

- **Personalizacja** jest poza serwisem materiałów: czyta zdarzenia i katalog treści.

## Funkcjonalności

Pełna lista funkcjonalności domeny, pogrupowana według modułu i odbiorcy.

### Katalog: struktura

- Typy materiałów: artykuł, audio, wideo.

- Kursy: kurs, moduły, lekcje w ustalonej kolejności; lekcja to miejsce materiału w module (wskazuje materiał dowolnego typu).

- Przypisanie materiału do jednego lub wielu experience; lista experience jest otwarta.

- Metadane: tytuł, streszczenie, czas trwania, poziom, grupa wiekowa. Wersje językowe materiału, tagów, autorów i słowniczka jako kopie rekordów z kolumną języka, niezależna publikacja każdego języka, oznaczanie nieaktualnych tłumaczeń.

- Tagi do filtrowania i do doboru treści przez inne domeny.

- Autorzy i recenzent merytoryczny jako podpis (imię, tytuł, zdjęcie).

- Bibliografia z odnośnikami w tekście.

- Słowniczek pojęć: redaktor oznacza pojęcie w tekście linkiem `term:kod`, a aplikacja po dotknięciu pokazuje definicję.

- Stały identyfikator materiału (id) niezależny od wersji; aplikacja wskazuje materiał i kurs wyłącznie po id.

### Katalog: redakcja i obieg

- Wersjonowanie: każda zmiana to nowa wersja, opublikowana jest jedna na język.

- Stany wersji: szkic, w recenzji, zatwierdzona, opublikowana, wycofana.

- Recenzja merytoryczna z komentarzem recenzenta.

- Publikacja i wycofanie materiału oraz kursu.

- Oznaczenie zmiany istotnej.

- Termin ponownego przeglądu treści i jedna lista wersji do przeglądu: opublikowane wersje materiałów i kursów, każda pozycja z rodzajem (`content` albo `course`).

- Dziennik obiegu: kto, kiedy, z jakiego stanu do jakiego.

- Ochrona przed równoczesną edycją tej samej wersji.

- Miękkie usuwanie materiału.

- Porównanie dwóch wersji materiału: serwis zwraca obie wersje, różnice w markdownie pokazuje panel.

### Katalog: format i walidacja

- Treść jako rozszerzony markdown z 21 typami bloków.

- Parsowanie i walidacja przy zapisie; błędna treść nie zostaje zapisana.

- Nadawanie identyfikatorów blokom.

- Wyliczanie struktury bloków dla aplikacji i czystego tekstu do wyszukiwania.

- Tekst zastępczy dla każdego bloku i minimalna wersja aplikacji dla materiału.

### Katalog: media

- Wskazywanie plików przez kod z wspólnego rejestru mediów.

- Spis plików użytych w każdej wersji.

- Magazyn plików za własnym interfejsem: S3, Azure Blob Storage albo DFS, zamiennie. Wideo w Vimeo; audio w magazynie albo w Vimeo, zależnie od konfiguracji.

### Katalog: powiązania

- Osadzenie quizu, testu, ćwiczenia lub narzędzia w treści.

- Lista „co dalej” po przeczytaniu, z kolejnością, etykietą i rolą (sprawdza, proponuje).

- Linki między materiałami.

- Spis odwołań i zapytanie „które opublikowane materiały wskazują ten kod”.

- Oznaczenie quizu jako wymaganego do ukończenia.

### Katalog: odczyt dla aplikacji

- Lista materiałów i kursów z filtrami: typ, tag, poziom, grupa wiekowa. Typ (artykuł, audio, wideo) dotyczy tylko materiałów; kurs nie ma typu. Experience nie jest filtrem do wyboru: pochodzi z tokenu BFF i zawęża każdy odczyt.

- Wyszukiwanie w języku użytkownika z tolerancją literówek, odmianą słów, podpowiedziami w trakcie pisania i fragmentem z trafieniem. Jedno wyszukiwanie obejmuje materiały i kursy: trafienie i podpowiedź niosą rodzaj (`content` albo `course`), a zapytanie można zawęzić do jednego rodzaju. Sortowanie list według reguł języka użytkownika.

- Szczegóły materiału: bloki, podpis autorów, bibliografia, „co dalej” oraz definicje pojęć użytych w treści.

- Szczegóły kursu: bloki treści kursu, definicje pojęć użytych w treści, moduły i lekcje.

- Pobranie wielu materiałów po id, dla innych domen i BFF.

- Stronicowanie kursorem, ETag, synchronizacja różnicowa. Synchronizacja to jeden strumień „co się zmieniło od”: zmienione i usunięte materiały oraz zmienione i usunięte kursy, z jednym znacznikiem kontynuacji.

- Paczka do użytku offline dla materiałów, które na to pozwalają.

### Aktywność: działania użytkownika

- Ulubione: dodanie, usunięcie, lista. Ulubionym może być materiał albo kurs; lista jest jedna i każda pozycja ma rodzaj.

- Postęp: procent, najdalsza pozycja, czas, stan (rozpoczęty, ukończony).

- Kontynuacja od miejsca, w którym użytkownik skończył.

- Historia otwartych i ukończonych materiałów.

- Zapis na kurs, ostatnia lekcja, postęp i ukończenie kursu.

- Stan list do odhaczania w materiale.

- Ocena materiału. Kursów się nie ocenia.

- Przyjmowanie zdarzeń zapisanych offline, bez dublowania.

- Usunięcie wszystkich danych użytkownika na żądanie (RODO).

### Aktywność: ukończenie

- Warunki ustawiane w materiale: próg czytania (procent i minimalny czas), wymagane quizy albo jedno i drugie.

- Sprawdzanie warunków po każdej zmianie postępu i po zdarzeniu `QuizCompleted`.

- Ukończenie kursu po ukończeniu wszystkich lekcji.

### Zdarzenia dla innych domen

- Publikacja i wycofanie materiału oraz kursu.

- Otwarcie i ukończenie materiału.

- Zapis na kurs i ukończenie kursu.

- Dodanie materiału albo kursu do ulubionych i ocena materiału.

### Funkcje dla panelu redakcyjnego

- Edycja materiałów, kursów, tagów, autorów, bibliografii i słowniczka pojęć.

- Lista „gdzie użyto” dla quizu, ćwiczenia, pliku i materiału.

- Sprawdzenie przy publikacji, czy wskazane kody istnieją w serwisach testów i ćwiczeń.

- Blokada publikacji materiału bez ustawionego warunku ukończenia.

## Model danych: schemat catalog

Schemat `catalog` trzyma treść i jej wersje. Usuwanie jest miękkie, a między schematami `catalog` i `activity` nie ma kluczy obcych.

| Tabela | Najważniejsze pola | Uwagi |
|---|---|---|
| `Content` | Id, Type, CreatedAt, UpdatedAt, IsDeleted | Stała tożsamość materiału, wspólna dla wszystkich języków |
| `ContentVersion` | Id, ContentId, Language, VersionNo, State, Title, Summary, DurationSec, Level, AgeBand, ReviewComment, PublishedAt, ReviewDueAt, IsMajorChange, SourceVersionId, CompletionPercent, CompletionMinSec, RowVersion | Wersja należy do jednego języka. Unikalny indeks filtrowany: jedna opublikowana wersja na materiał i język |
| `ContentVersion` – treść | BodyMarkdown, BodyFormatVersion | Zapisany jest tylko markdown (źródło prawdy) i wersja jego formatu. Bloki JSON (`BodyJson`, z `BodySchemaVersion`) serwis wylicza przy każdym odczycie, bez pamięci podręcznej; czysty tekst (`BodyText`) wylicza przy indeksowaniu |
| `ContentVersion` – mobile | MinAppVersion, AllowOffline, OfflineSizeBytes | |
| `ContentVersionExperience` | VersionId, ExperienceCode | Jeden lub wiele; kod experience ze słownika |
| `ContentVersionTag`, `Tag` | VersionId, TagCode; Code, Language, Name | Tag: wiersz na kod i język |
| Term | Id, Code, Name, Definition, Language, UpdatedAt, IsDeleted | Słowniczek pojęć, wiersz na kod i język; Code to cel linku term:. Użycia trafiają do spisu odwołań |
| `Person` | Code, Language, Name, Title, Bio, PhotoMediaCode | Podpis autora i recenzenta, wiersz na kod i język. Konta panelu to osobny byt |
| `ContentVersionPerson` | VersionId, PersonCode, Role, Order | Role: autor, recenzent merytoryczny |
| `ContentVersionSource` | VersionId, Code, Order, Text, Url, Doi | Bibliografia; `Code` to cel odnośnika `cite:` |
| `ContentVersionFollowUp` | VersionId, Order, Kind, Code, Label, Role, RequiredForCompletion | Lista „co dalej”; role: sprawdza, proponuje |
| `ContentVersionReference` | VersionId, Kind, Code, Placement, Role, RequiredForCompletion | Spis odwołań wyliczany przy zapisie |
| `ContentVersionMedia` | VersionId, MediaCode | Kody plików ze wspólnego rejestru mediów; wyliczane przy zapisie |
| `ContentVersionChecklistItem` | VersionId, BlockId, ItemId | Pozycje list do odhaczania z treści; wyliczane przy zapisie |
| `Course` | Id, CreatedAt, UpdatedAt, IsDeleted | Jak `Content`, bez typu |
| `CourseVersion` | Id, CourseId, Language, VersionNo, State, Title, Summary, BodyMarkdown, BodyFormatVersion, DurationSec, Level, AgeBand, ReviewComment, PublishedAt, ReviewDueAt, IsMajorChange, SourceVersionId, RowVersion | Tytuł, streszczenie i treść jak w wersji materiału (ten sam format i ten sam zapis markdownu). Bez warunków ukończenia, autorów, bibliografii i listy „co dalej” |
| `CourseVersionExperience`, `CourseVersionTag` | VersionId, ExperienceCode; VersionId, TagCode | |
| `CourseModule` | CourseVersionId, Order, Title | |
| `Lesson` | CourseModuleId, Order, ContentId | Lekcja wskazuje materiał |
| `CourseVersionReference` | VersionId, Kind, Code | Spis odwołań z treści kursu wyliczany przy zapisie (zawsze z treści, bez ról i warunków ukończenia) |
| `CourseVersionMedia` | VersionId, MediaCode | Kody plików z treści kursu; wyliczane przy zapisie |
| `WorkflowLog` | VersionId, FromState, ToState, UserId, At, Comment | Dziennik obiegu; UserId to konto panelu. Wpisy należą do wersji i powstają razem ze zmianą jej stanu; wersje materiału i kursu mają własne tabele dziennika |
| `OutboxMessage` | Id, Type, Payload, CreatedAt, PublishedAt, HandledAt, SentAt | Zdarzenia domenowe |

Pliki należą do wspólnego rejestru mediów, poza schematem `catalog`. Rejestr zapisuje klucz pliku w magazynie, a adresy do odtwarzania i pobierania generuje interfejs magazynu (wgraj, podaj tymczasowy adres, usuń). Rejestr to osobny serwis (`src/Services/Media`); kontrakt: `docs/contracts/bff-media.md`.

## Model danych: schemat activity

Schemat `activity` trzyma dane użytkownika. Usuwanie jest twarde, bo to dane osobowe, a materiał wskazywany jest przez samo `ContentId` (kurs przez `CourseId`).

| Tabela | Najważniejsze pola | Uwagi |
|---|---|---|
| `Favorite` | UserId, Kind, SubjectId, AddedAt | `Kind`: `content` albo `course`; `SubjectId` to odpowiednio `ContentId` albo `CourseId`. Unikalne: użytkownik, rodzaj, identyfikator |
| `UserContentState` | UserId, ContentId, LastVersionId, ProgressPercent, MaxPosition, TimeSpentSec, Status, FirstOpenedAt, LastActivityAt, CompletedAt, ClientUpdatedAt | Zapis typu „tylko wyższa wartość”, bezpieczny przy powtórkach |
| `Enrollment` | UserId, CourseId, CourseVersionId, LastLessonId, EnrolledAt, CompletedAt | |
| `BlockState` | UserId, ContentId, BlockId, ItemId, Done, At | Stan pozycji list do odhaczania (blok `checklist`) |
| `ContentRating` | UserId, ContentId, Rating, At | |
| `ProcessedClientEvent` | UserId, ClientEventId, ReceivedAt | Odrzuca powtórnie wysłane zdarzenia offline |
| `OutboxMessage` | Id, Type, Payload, CreatedAt, PublishedAt, HandledAt, SentAt | |

Oba schematy mają osobny `DbContext` w Entity Framework i mogą zostać później rozdzielone na dwa serwisy bez zmiany modelu.

## Format treści: rozszerzony markdown

Treść wersji zapisujemy jako rozszerzony markdown, bo jest czytelny w bazie i zostawia otwartą drogę do importu lub generowania treści z AI w przyszłości. Telefon dostaje wyliczoną z niego listę bloków w JSON i niczego nie parsuje.

Przykładowy materiał zawierający wszystkie dozwolone elementy składni:

````markdown
## Dlaczego sen jest ważny {#s1}

Dorosły potrzebuje **7–9 godzin snu** na dobę [1](cite:z1). Za zasypianie odpowiada między innymi [melatonina](term:melatonina), a jej rytm wyznacza *zegar biologiczny*. Więcej w [poradniku o rytmie dobowym](content:0192f4a1-6b3c-7d2e-8f41-5a6b7c8d9e01) i w [zaleceniach zewnętrznych](https://example.org/sen).

:::stat{#st1 value="7–9 h" label="snu na dobę zaleca się dorosłym"}
:::

![Fazy snu w ciągu nocy](media:1vBzKnY4HTEUe0WykeWiuJ "Jeden cykl trwa około 90 minut")

> Sen to nie strata czasu, tylko część zdrowia.

:::quote{#q1 author="dr Anna Przykładowa" source="Poradnia snu" variant=pull}
Regularna pora wstawania działa lepiej niż wczesne kładzenie się.
:::

---

## Jak przygotować się do snu {#s2}

### Wieczorem {#s3}

- Ogranicz ekrany
    - telefon odłóż godzinę przed snem
    - telewizor ścisz i przyciemnij
- Zjedz lekką kolację

#### Sypialnia {#s4}

1. Wywietrz pokój
2. Zasłoń okna

##### Temperatura i światło {#s5}

| Warunek | Zalecenie |
| --- | --- |
| Temperatura | 17–19 °C |
| Światło | pełne zaciemnienie |

:::callout{#c1 variant=warning title="Kiedy to za mało"}
Jeśli bezsenność trwa ponad 3 tygodnie, porozmawiaj z lekarzem.
:::

:::steps{#k1 title="Oddech 4-7-8"}
1. Wdech nosem przez 4 sekundy
2. Zatrzymaj oddech na 7 sekund
3. Wydech ustami przez 8 sekund
:::

:::video{#v1 media=57E8Ajp3mbYxokJpIaVtv0 title="Oddech 4-7-8 krok po kroku"}
:::

:::audio{#a1 media=2oWtZKk4FOd1qicROYSEI3 title="Relaksacja przed snem"}
:::

:::gallery{#g1}
![Zaciemniona sypialnia](media:6S6bAaG6dtF922BhSz6cFQ)
![Uchylone okno](media:0ploGG5RVOQtKvxSPK6Iws)
:::

:::checklist{#l1 title="Przed snem"}
- [ ] Wywietrz sypialnię {#i1}
- [ ] Odłóż telefon {#i2}
:::

:::expandable{#x1 title="Co z drzemkami w ciągu dnia?"}
Krótka drzemka do 20 minut nie szkodzi, dłuższa utrudnia zasypianie.
:::

:::faq{#f1}
### Czy kawa po południu szkodzi? {#p1}
Kofeina działa kilka godzin, więc ostatnią kawę wypij wczesnym popołudniem.

### Czy alkohol pomaga zasnąć? {#p2}
Ułatwia zaśnięcie, ale pogarsza jakość snu.
:::

:::takeaways{#t1 title="Zapamiętaj"}
- Stała pora wstawania
- Chłodna, ciemna sypialnia
:::

:::attachment{#z1 media=75zRmz6h4w19gyycOQHL9R label="Pobierz dziennik snu"}
:::

:::content{#m1 code=0192f4a1-6b3c-7d2e-8f41-5a6b7c8d9e02}
:::

:::link{#n1 url="https://example.org/higiena-snu" title="Higiena snu" source="example.org"}
:::

:::embed{#e1 kind=quiz code=3id2LcOoG1ViorLJ4Yiby0}
:::
````

### Zasady składni

- Zwykły markdown: nagłówki na czterech poziomach (`##` do `#####`), akapit, listy, cytat `>`, linia `---`, obraz, tabela do 3 kolumn.

- W tekście tylko: `**pogrubienie**`, `*kursywa*` i `[tekst](cel)`.

- Cel linku: `https:` (zewnętrzny), `content:<id>` (materiał, id jako GUID z myślnikami), `cite:kod` (źródło z bibliografii), `term:kod` (pojęcie ze słowniczka), `#id` (miejsce w tym samym tekście: nagłówek, blok specjalny, pytanie albo pozycja do odhaczania).

- Blok specjalny: `:::nazwa{pola}`, treść, zamknięcie `:::`. Blok bez treści też jest zamykany.

- Pliki zawsze przez identyfikator z rejestru mediów (`media:<id>`), nigdy przez adres.

- Bez HTML, kolorów, czcionek i kolumn. O wyglądzie decyduje aplikacja.

- Tytuł materiału jest w kolumnie, nie w treści.

### Identyfikatory

- Obowiązkowe przy nagłówkach, blokach specjalnych i pozycjach list do odhaczania.

- Zwykłe akapity i listy ich nie mają.

- Brakujące id nadaje serwis przy zapisie i dopisuje do tekstu, więc treść można zapisać bez nich.

### Zapis wersji

1.  Parsowanie i walidacja. Nieznany blok, brak wymaganego pola lub nieistniejący kod blokują zapis.

2.  Nadanie brakujących id.

3.  Zapis markdownu z nadanymi id. `BodyJson` (bloki z `fallbackText`) i `BodyText` (czysty tekst do wyszukiwania) nie są zapisywane: bloki powstają z markdownu przy odczycie, tekst przy indeksowaniu.

4.  Odświeżenie spisu odwołań i powiązań z mediami.

Parser działa tylko na serwerze. Kandydatem jest biblioteka Markdig, która ma kontenery `:::` i atrybuty w klamrach, więc cała składnia mieści się w gotowych rozszerzeniach. Do potwierdzenia przy wyborze wersji biblioteki.

Panel ma edytor dokumentowy WYSIWYG, który zapisuje treść jako markdown i odczytuje ją z powrotem bez strat.

### Treść kursu

Wersja kursu ma treść w tym samym formacie co wersja materiału i zapisuje się tak samo: parsowanie i walidacja, nadanie brakujących id, zapis samego markdownu; bloki powstają przy odczycie, czysty tekst przy indeksowaniu.

- Te same sprawdzenia odwołań: `content:<id>` i `:::content` muszą wskazywać istniejący materiał, `term:kod` istniejące pojęcie w języku wersji. Przy publikacji treść jest sprawdzana ponownie; wskazanie, które przestało istnieć, blokuje publikację (jak w materiale).
- Kurs nie ma bibliografii, więc odnośnik `cite:` w treści kursu blokuje zapis (nie ma źródła, które mógłby wskazać).
- Blok `:::checklist` jest w treści kursu niedozwolony: stan odhaczeń moduł Aktywność prowadzi tylko dla materiału.
- Osadzenia (`:::embed`) i media są dozwolone; nie tworzą warunków ukończenia (kurs kończą jego lekcje). Odwołania i kody plików z treści kursu są zapisywane przy zapisie wersji we własnym spisie odwołań i spisie plików kursu: z nich odczyt szczegółów kursu podaje pojęcia i kody plików, a lista „gdzie użyto” pokazuje wersje kursów obok wersji materiałów.
- Nowa wersja i tłumaczenie kursu zaczynają od treści wersji źródłowej.

## Dozwolone elementy składni

Poniżej komplet elementów, które parser przyjmuje: 7 znaczników w tekście i 21 typów bloków. Wszystko spoza tej listy blokuje zapis wersji.

### Formatowanie w tekście

| Element | Zapis | Opis |
|---|---|---|
| Pogrubienie | `**tekst**` | Wyróżnienie ważnego fragmentu |
| Kursywa | `*tekst*` | Lżejsze wyróżnienie, tytuły, terminy obce |
| Link zewnętrzny | `[tekst](https://adres)` | Otwiera stronę w przeglądarce; tylko `https` |
| Link do materiału | `[tekst](content:<id>)` | Otwiera inny materiał w aplikacji |
| Odnośnik do źródła | `[1](cite:kod)` | Wskazuje pozycję bibliografii tej wersji |
| Miejsce w tekście | `[tekst](#id)` | Przewija do nagłówka albo bloku o tym id w tej samej treści; link do id, którego w niej nie ma, blokuje zapis. W JSON: `kind` = `place` |
| Pojęcie | `[tekst](term:kod)` | Po dotknięciu pokazuje definicję ze słowniczka |

Formatowanie działa w akapitach, listach, cytatach, komórkach tabeli i w treści bloków specjalnych. Nagłówki, podpisy obrazów i wartości pól to zwykły tekst.

### Bloki w zwykłym markdownie

| Blok | Zapis | Opis i ograniczenia |
|---|---|---|
| Nagłówek | `##`, `###`, `####`, `#####` | Cztery poziomy. Dwa pierwsze tworzą spis treści i rozdziały do nawigacji. Poziomów nie wolno przeskakiwać. `#` jest niedozwolony, bo tytuł materiału jest poza treścią. Id obowiązkowe: `## Tytuł {#id}` |
| Akapit | tekst oddzielony pustą linią | Podstawowy blok treści |
| Lista | `- pozycja` lub `1. pozycja` | Punktowana lub numerowana, do 2 poziomów zagnieżdżenia |
| Cytat | `> tekst` | Prosty cytat bez autora; z autorem: blok `:::quote` |
| Obraz | `![alt](media:<id> "podpis")` | Tekst alternatywny obowiązkowy, podpis opcjonalny. Plik tylko przez identyfikator z rejestru mediów. Powiększanie po dotknięciu |
| Linia | `---` | Odstęp między częściami materiału |
| Tabela | tabela markdown | Do 3 kolumn, pierwszy wiersz jest nagłówkiem, bez scalania komórek |

### Bloki specjalne

Zapis: `:::nazwa{#id pole=wartość}`, treść, zamknięcie `:::`. Id jest obowiązkowe w każdym bloku specjalnym.

| Blok | Pola | Zawartość | Opis |
|---|---|---|---|
| `:::callout` | `variant` wymagane: info, tip, warning, doctor; `title` opcjonalne | akapity i listy | Ramka wyróżniająca informację, wskazówkę lub ostrzeżenie; `doctor` to „kiedy do lekarza” |
| `:::quote` | `author`, `source` opcjonalne; `variant=pull` opcjonalne | akapit | Cytat z autorem i źródłem albo wyróżnione zdanie z tekstu |
| `:::steps` | `title` opcjonalne | lista numerowana; krok może zawierać obraz | Instrukcja krok po kroku |
| `:::takeaways` | `title` opcjonalne | lista punktowana | Najważniejsze wnioski z materiału |
| `:::checklist` | `title` opcjonalne | pozycje `- [ ] tekst {#id}` | Lista do odhaczania; stan zapisuje moduł Aktywność |
| `:::expandable` | `title` wymagane | bloki zwykłego markdownu | Treść zwinięta, rozwijana po dotknięciu |
| `:::faq` | brak | pytania jako `### Pytanie`, pod każdym odpowiedź | Lista pytań z rozwijanymi odpowiedziami; pytania nie trafiają do spisu treści |
| `:::gallery` | brak | od 2 do 10 obrazów | Obrazy przesuwane palcem |
| `:::video` | `media` wymagane; `title` opcjonalne | pusta | Odtwarzacz wideo |
| `:::audio` | `media` wymagane; `title` opcjonalne | pusta | Odtwarzacz audio |
| `:::stat` | `value` i `label` wymagane | pusta | Wyróżniona liczba z opisem |
| `:::attachment` | `media` i `label` wymagane | pusta | Plik do pobrania, np. karta pracy |
| `:::content` | `code` wymagane (id materiału) | pusta | Karta prowadząca do innego materiału |
| `:::link` | `url` i `title` wymagane; `source` opcjonalne | pusta | Karta linku zewnętrznego |
| `:::embed` | `kind` wymagane: quiz, exercise, test, tool; `code` wymagane (identyfikator) | pusta | Osadzenie elementu z innej domeny; materiał zna tylko rodzaj i identyfikator |

### Reguły wspólne

- Id to litery, cyfry i myślnik, unikalne w obrębie wersji. Brakujące nadaje serwis przy zapisie.

- Identyfikator pliku (`media:<id>`, pole `media`) i elementu z innej domeny (pole `code` w `:::embed`) to GUID zapisany w base62: zawsze 22 znaki z alfabetu `0-9A-Za-z` (wartości 0–61 w tej kolejności), liczba 128-bitowa z bajtów GUID-a w kolejności big-endian, dopełniona z lewej znakiem `0`. Wielkość liter ma znaczenie. Materiał (`content:`, pole `code` w `:::content`) jest wskazywany id: GUID w zapisie z myślnikami (`xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx`), jak na brzegu API; wielkość liter nie ma znaczenia. Kody własne (`term:`, `cite:`) pozostają tekstem.

- Wartość pola ze spacją zapisuje się w cudzysłowie: `title="Zanim zaczniesz"`.

- Bloków specjalnych nie zagnieżdża się w sobie.

- Niedozwolone: HTML, nagłówek `#`, obraz lub plik wskazany adresem, tabela szersza niż 3 kolumny, blok kodu, nieznana nazwa bloku, nieznane pole.

- Dla każdego bloku serwis wylicza tekst zastępczy, który starsza wersja aplikacji pokaże zamiast nieznanego bloku.

Poza blokami, jako dane wersji: autorzy, recenzent, bibliografia, tagi, lista „co dalej”. Zastrzeżenie medyczne aplikacja dokleja sama według typu materiału. Transkrypcja i napisy są polami pliku w rejestrze mediów.

## Powiązania z quizami, testami i ćwiczeniami

Powiązania zapisuje wyłącznie materiał: przechowuje rodzaj i kod, a serwisy testów i ćwiczeń nic o materiałach nie wiedzą.

- **W treści:** blok `:::embed` w wybranym miejscu materiału.

- **Po przeczytaniu:** lista „co dalej” na wersji (`ContentVersionFollowUp`) z kolejnością i etykietą przycisku.

- **Relacja wiele do wielu:** materiał wskazuje wiele kodów, a ten sam kod może wskazywać wiele materiałów.

- **Rola odwołania:** `sprawdza` (quiz sprawdza wiedzę z tego materiału) albo `proponuje` (zwykła propozycja). Domyślnie `sprawdza` dla quizu, `proponuje` dla reszty.

- **Spis odwołań:** `ContentVersionReference`, wyliczany przy zapisie z obu powyższych.

### Zapytanie w drugą stronę

Serwis materiałów odpowiada na pytanie „które opublikowane materiały wskazują ten kod”, z filtrem experience. Korzystają z niego:

- panel redakcyjny, gdy wycofuje quiz lub ćwiczenie,

- BFF na ekranie testu lub wyniku, w sekcji „Tu zdobędziesz tę wiedzę” (tylko rola `sprawdza`).

Materiały dobierane do wyniku testu, np. przy podwyższonym PHQ-9, to reguły modułu zaleceń, a nie powiązania. BFF łączy oba źródła i usuwa powtórzenia.

### Składanie ekranu

1.  BFF pobiera materiał z blokami i listą „co dalej”.

2.  Zbiera kody i dociąga dane jednym zapytaniem do serwisu testów i jednym do serwisu ćwiczeń.

3.  Aplikacja rysuje osadzenia w treści, a po przekroczeniu progu czytania pokazuje przyciski „co dalej”.

4.  Gdy serwis odpowie „niedostępne dla tego użytkownika”, osadzenie zamienia się w komunikat, a przycisk znika.

Przy publikacji panel sprawdza w serwisach testów i ćwiczeń, czy wszystkie kody istnieją.

## Zaliczanie materiału i zdarzenia

O tym, kiedy materiał jest ukończony, decyduje jego definicja: redaktor ustawia próg czytania, wymagane quizy albo jedno i drugie.

- Warunki ukończenia ustawia redaktor w wersji materiału. Są dwa rodzaje: próg czytania i wymagane quizy.

- Próg czytania: `CompletionPercent` i `CompletionMinSec`. Puste pola oznaczają, że czytanie nie jest warunkiem.

- Wymagane quizy: znacznik `RequiredForCompletion` przy odwołaniu. Zaznaczone dwa oznaczają oba, jeden oznacza jeden, żaden oznacza, że quiz nie jest warunkiem.

- Materiał jest ukończony, gdy spełnione są wszystkie ustawione warunki.

- Co najmniej jeden warunek musi być ustawiony. Panel nie pozwoli opublikować materiału bez żadnego.

- Próg zaliczenia samego quizu należy do serwisu testów.

- Skutek: gdy materiał wymaga quizu, moduł Aktywność odbiera zdarzenie `QuizCompleted` z serwisu testów. To jedyne miejsce, w którym materiały słuchają innej domeny.

- Kurs jest ukończony, gdy ukończone są wszystkie jego lekcje.

- Grywalizacja słucha zdarzeń; materiały nie znają punktów ani odznak.

| Zdarzenie | Źródło | Kto słucha |
|---|---|---|
| `ContentPublished`, `ContentWithdrawn` | Katalog | Personalizacja, wyszukiwanie, powiadomienia |
| `CoursePublished`, `CourseWithdrawn` | Katalog | Personalizacja, wyszukiwanie, powiadomienia |
| `ContentOpened` | Aktywność | Personalizacja |
| `ContentCompleted` | Aktywność | Grywalizacja, personalizacja |
| `CourseEnrolled`, `CourseCompleted` | Aktywność | Grywalizacja, personalizacja |
| `FavoriteAdded` (materiał), `CourseFavoriteAdded` (kurs), `ContentRated` | Aktywność | Personalizacja |
| `QuizCompleted` | Serwis testów | Grywalizacja |
| `ExerciseCompleted` | Serwis ćwiczeń | Grywalizacja |

Zdarzenia wychodzą przez tabelę outbox w tej samej transakcji co zmiana danych.

## Wielojęzyczność

Materiał jest jeden dla wszystkich języków, a każdy język ma własną linię wersji z własnym obiegiem i publikacją. Na start polski i angielski; lista języków jest słownikiem, tak jak experience.

### Model

- `Content` to tożsamość wspólna dla języków: kod, typ, ulubione i postęp odnoszą się do niej.

- `ContentVersion` należy do jednego języka (`Language`, np. `pl`, `en`). Opublikowana jest co najwyżej jedna wersja na materiał i język.

- Tłumaczenie powstaje jako nowa wersja w innym języku, utworzona z wersji źródłowej (`SourceVersionId`). Panel kopiuje ustawienia (experience, tagi, warunki ukończenia, „co dalej”), tłumacz podmienia teksty.

- Języki publikują się niezależnie: wersja polska może wyjść dziś, angielska za miesiąc, a poprawka literówki po polsku nie rusza angielskiej.

- Gdy w języku źródłowym wyjdzie wersja oznaczona jako zmiana istotna, panel oznacza tłumaczenia jako nieaktualne.

- Kursy działają tak samo: wersja kursu ma język, lekcje wskazują materiał. Panel nie pozwoli opublikować kursu w języku, w którym brakuje którejś lekcji.

### Co jeszcze jest tłumaczone

- Jedna zasada dla wszystkich danych z tekstem: rekord jest kopiowany na każdy język i ma kolumnę `Language`, a odczyt przełącza się tą kolumną. Kopie tego samego rekordu łączy wspólny kod.

- Wersja materiału i wersja kursu: kopia per język, połączona wspólnym `ContentId`.

- Tagi, autorzy i pojęcia słowniczka: wiersz na kod i język. Materiał wskazuje je przez kod, a nazwę w języku żądania dobiera odczyt.

- Bibliografia i etykiety „co dalej” należą do wersji, więc kopiują się razem z nią.

- Dane bez tekstu, np. zdjęcie autora, są powtarzane w każdej kopii; panel pilnuje, żeby były zgodne.

- Media: wersja językowa wskazuje własne kody plików, jeśli nagranie lub grafika z tekstem różnią się między językami. Tekst alternatywny, napisy i transkrypcja per język należą do rejestru mediów.

- Kody quizów i ćwiczeń są wspólne; ich wersje językowe to sprawa ich serwisów.

### Odczyt, sortowanie i wyszukiwanie

- Język żądania ustala BFF na podstawie ustawień użytkownika i przekazuje go do serwisu. Każda lista i każde wyszukiwanie zwraca tylko materiały opublikowane w tym języku. Materiał bez wersji w języku użytkownika jest dla niego niewidoczny, także w ulubionych i historii; nie ma języka zastępczego.

- Wszystkie dane zależne od języka to wiersze z kolumną `Language`; odczyt filtruje po języku żądania. Nowy język nie wymaga zmiany schematu.

- Sortowanie alfabetyczne używa reguł danego języka (collation dobierane ze słownika języków, np. polskie dla `pl`), żeby „Ł” i „Ś” trafiały na właściwe miejsce.

- Wyszukiwanie pełnotekstowe działa na tytule i czystym tekście wersji (`Title`, `BodyText`), z filtrem po `Language`, bez rozróżniania znaków diakrytycznych („zolw” znajduje „żółw”).

- Wyszukiwanie ma być jak najbardziej przyjazne użytkownikowi: wybacza literówki („bezsenosc” znajduje „bezsenność”), znajduje odmienione formy słów, podpowiada w trakcie pisania i pokazuje fragment tekstu z trafieniem. Realizuje je Meilisearch uruchomiony w Kubernetes.

### Co trafia do wyszukiwania

- Indeksowany jest czysty tekst `BodyText`, a nie `BodyMarkdown`. Serwis wylicza go z listy bloków w chwili indeksowania (nie jest zapisywany w bazie), więc znaczniki składni nigdy nie trafiają do indeksu.

- Do `BodyText` wchodzą: nagłówki, akapity, listy, cytaty, komórki tabel, treść bloków specjalnych, podpisy obrazów oraz pola `title` i `label`.

- Nie wchodzą: identyfikatory, nazwy bloków i pól, kody, adresy, warianty.

- Poza `BodyText` przeszukiwane są tytuł, streszczenie i nazwy tagów w języku żądania. Trafienie w tytule waży więcej niż w treści.

- Opublikowany kurs jest dokumentem tego samego indeksu co materiały, z tymi samymi polami (tytuł, streszczenie, tagi, `BodyText` treści kursu, experience, poziom, grupa wiekowa) oraz tytułami modułów jako przeszukiwanym tekstem (po tagach, przed treścią); zapytanie o tytuł modułu znajduje kurs. Lekcja nie ma własnego tytułu (wskazuje materiał), więc nie ma czego indeksować. Dokument ma pole rodzaju (`content` albo `course`); typ i tytuły modułów ma tylko jeden z rodzajów (typ materiał, tytuły modułów kurs).

- Wyszukiwanie jest ukryte za własnym interfejsem (szukaj, zaindeksuj wersję, usuń z indeksu). Implementacją jest Meilisearch z indeksem na każdy język, zasilany zdarzeniami publikacji i wycofania wersji materiałów i kursów. Wymiana silnika nie zmienia reszty serwisu.

### Aktywność

- Ulubione (materiały i kursy), ukończenie i ocena są wspólne dla języków: kto ukończył materiał po polsku, ma go ukończony także po przełączeniu na angielski.

- Pozycja czytania jest zapisywana z językiem wersji, bo długość tekstu różni się między językami.

- Zdarzenia niosą język wersji.

## Wymagania mobilne

Aplikacja jest projektowana w podejściu mobile first i najpewniej będzie wyłącznie mobilna, więc API projektujemy pod telefon ze starszą wersją aplikacji i słabym zasięgiem.

- **Stare wersje aplikacji:** każdy blok ma `fallbackText`, nieznany blok aplikacja zastępuje tym tekstem. Wersję struktury (`BodySchemaVersion`) podaje odczyt razem z blokami, a materiał może wymagać `MinAppVersion`.

- **Offline:** flaga `AllowOffline` i rozmiar paczki. Postęp i odhaczenia trafiają do kolejki w telefonie i są wysyłane później z identyfikatorem zdarzenia klienta.

- **Bez dubli:** `ProcessedClientEvent` odrzuca powtórki, a postęp zapisuje się tylko wtedy, gdy jest wyższy.

- **Listy:** stronicowanie kursorem, nie numerem strony.

- **Oszczędność transferu:** ETag na treści wersji i synchronizacja różnicowa „co się zmieniło od”.

- **Media:** warianty rozmiaru obrazów, osobny adres do strumieniowania i do pobrania.

- **Gotowa struktura:** telefon dostaje bloki w JSON, markdown zostaje na serwerze.

## Zasady

- Dane materiałów zmienia się wyłącznie przez panel redakcyjny.

- Materiału nie usuwa się bez usunięcia jego quizu.

- Ostrzeżenia dla redaktora po zmianie treści są funkcją panelu.

- Quiz i ćwiczenie można osadzić w treści lub zaproponować po przeczytaniu.

- Powiązania z quizami, testami i ćwiczeniami przechowuje materiał, jako rodzaj i kod.

- Format zapisu to rozszerzony markdown, parsowany na serwerze. Każdy blok specjalny ma zamknięcie.

- Warunki ukończenia ustawia się w definicji materiału: próg czytania (procent, minimalny czas), wymagane quizy albo jedno i drugie. Co najmniej jeden warunek jest obowiązkowy.

- Autor to podpis pod treścią. Redaktor i operator to konta panelu i nie muszą być autorami.

- Experience i języki są słownikami; nowy wpis nie wymaga zmiany modelu.

- Dane zależne od języka to kopie rekordu z kolumną `Language`.

- Pliki trafiają do wspólnego magazynu obiektowego za własnym interfejsem: S3 (SeaweedFS w Kubernetes), Azure Blob Storage albo DFS, po jednym na wdrożenie. Wideo przechowuje Vimeo.

- Panel ma pełny edytor dokumentowy WYSIWYG, obejmujący wszystkie elementy formatu.

## Do ustalenia przed implementacją

- **Wersja biblioteki Markdig** i potwierdzenie, że jej rozszerzenia pokrywają całą składnię.
- **Kontrakty z serwisem testów i serwisem ćwiczeń**, które nie istnieją; do tego czasu obowiązują ograniczenia z sekcji „Architektura”.
