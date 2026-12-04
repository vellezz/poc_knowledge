# Zdarzenia serwisu materiałów na magistrali (RabbitMQ)

Obowiązuje od wyrównania do wzorca organizacji (plan `docs/superpowers/plans/2026-12-02-template-alignment.md`; outbox
i inbox EF MassTransit, `Materials.Worker`). Kontrakty to rekordy
z projektu `src/Services/Materials/Materials.Contracts` (pakiet `Materials.Contracts`, bez zależności). Transport: MassTransit
8.5 (ostatnia linia Apache-2.0) na RabbitMQ; serializacja MassTransit (koperta JSON, `application/vnd.masstransit+json`, pola
camelCase).

## Procesy i konfiguracja

| Proces | Rola w zdarzeniach |
|---|---|
| `Materials.Api` | Zapisuje zdarzenia do outboxa w tej samej transakcji co zmianę danych. **Nie wysyła ich** na brokera (dostarczanie wyłączone). |
| `Materials.Worker` | Dostarcza outbox na brokera (usługa dostarczania MassTransit) i hostuje konsumentów z inboxem: indeksowanie wyszukiwania z własnych zdarzeń publikacji i wycofania materiałów i kursów, `QuizCompleted` z serwisu testów. Komendy konsumentów działają jako tożsamość systemowa (wszystkie zakresy, bez `sub`). |

| Klucz | Znaczenie |
|---|---|
| `ConnectionStrings:RabbitMq` | wymagany w obu procesach: `amqp://użytkownik:hasło@host:port/vhost` (`amqps://…` dla TLS). Sekret: tylko zmienna środowiskowa / magazyn sekretów (`ConnectionStrings__RabbitMq`), nigdy plik w repozytorium. Brak wartości zatrzymuje start magistrali. |
| `ConnectionStrings:Materials` | baza (outbox, inbox i dane w schemacie `materials`) — ta sama dla Api i Workera |
| `Meilisearch:*` | Worker potrzebuje silnika do indeksowania (te same klucze co Api) |

Start procesu nie czeka na brokera. Lokalnie: `docker compose up -d mssql rabbitmq meilisearch`, potem
`ConnectionStrings__RabbitMq=amqp://guest:guest@localhost:5672/` dla Api i Workera.

## Publikacja (outbox → broker)

- Zdarzenie domenowe agregatu → tłumacz na kontrakt (`Application/IntegrationEvents`) → publikacja do outboxa EF
  MassTransit (tabele `materials.OutboxMessage`, `materials.OutboxState`) w tym samym zapisie i tej samej transakcji
  (READ COMMITTED) co zmiana danych. Wycofana transakcja nie zostawia wiadomości.
- Worker (usługa dostarczania outboxa) wysyła zatwierdzone wiadomości na exchange kontraktu, z potwierdzeniem brokera, i usuwa
  je z outboxa. Wiadomości jednej transakcji wychodzą w kolejności zapisu. **Zmiana względem R5: brak gwarancji kolejności
  między transakcjami** (dawny dispatcher zachowywał kolejność w obrębie źródła); odbiorca, który jej potrzebuje, porządkuje po
  `occurredAt` albo uzgadnia stan.
- `MessageId` koperty nadaje MassTransit przy zapisie do outboxa (nie zmienia się przy ponownej próbie wysłania). Dostarczanie
  jest „co najmniej raz”: wiadomość może wyjść drugi raz, gdy broker przyjął ją, a Worker nie zdążył tego zapisać (np. awaria
  procesu albo bazy w tej chwili). **Odbiorca musi eliminować duplikaty po `MessageId`** (albo po `eventId` z treści).
- Broker niedostępny: zapisy Api działają bez zmian (outbox jest w bazie), wiadomości czekają w outboxie, a Worker wysyła je
  po powrocie brokera. Restart Workera nie gubi zaległych wiadomości.
- Niedostępny Meilisearch **nie** powoduje ponownych publikacji: wiadomość jest już na brokerze, ponawia ją tylko konsument
  indeksowania (patrz niżej).
- **Nie ma powtórki historii.** Publikacja na exchange, z którym nie jest związana żadna kolejka, jest przez brokera
  potwierdzona i przepada. Odbiorca musi zadeklarować i związać swoją kolejkę (trwałą) **zanim** zacznie polegać na
  zdarzeniach; zdarzeń sprzed powiązania nie dostanie.

## Topologia — na czym polegają inne serwisy

| Element | Nazwa | Uwagi |
|---|---|---|
| Exchange typu wiadomości | `Materials.Contracts:<Typ>` np. `Materials.Contracts:ContentPublished` | fanout, trwały. Nazwę ustala nasz formater (`MessagingTopology`) z nazwy typu, więc nie zmieni się przy przeniesieniu typu do innej przestrzeni nazw CLR; jest taka sama, jaką domyślnie wyliczy MassTransit odbiorcy dla `Materials.Contracts.<Typ>`. Odbiorca wiąże z nim własną kolejkę. |
| Typ w kopercie (`messageType`) | `urn:message:Materials.Contracts:<Typ>` | Wylicza go MassTransit z **przestrzeni nazw i nazwy typu CLR**. Dlatego przestrzeń nazw `Materials.Contracts` i nazwy typów są zamrożone jako część kontraktu (zmiana nazwy to nowy kontrakt). |

Oba zestawy nazw dla każdego kontraktu są zapisane literałami w teście `ContractTopologyTests`: zmiana nazwy lub przeniesienie
typu (albo nowy kontrakt bez wpisu) łamie testy.

Publikowane typy: `ContentPublished`, `ContentWithdrawn`, `CoursePublished`, `CourseWithdrawn` (katalog); `ContentOpened`,
`ContentCompleted`, `ContentRated`, `FavoriteAdded`, `CourseFavoriteAdded`, `CourseEnrolled`, `CourseCompleted` (biblioteka).

### Pola zdarzeń katalogu i ulubionych

Każde zdarzenie ma `EventId` (nowy przy każdej publikacji) i `OccurredAt`.

```text
ContentPublished(Guid EventId, DateTimeOffset OccurredAt, Guid ContentId, string Slug, Guid VersionId, string Language,
                 string ContentType, string[] Experiences, string[] Tags, bool IsMajorChange)
ContentWithdrawn(Guid EventId, DateTimeOffset OccurredAt, Guid ContentId, string Slug, Guid VersionId, string Language)
CoursePublished(Guid EventId, DateTimeOffset OccurredAt, Guid CourseId, string Slug, Guid CourseVersionId, string Language,
                string[] Experiences, string[] Tags, bool IsMajorChange)
CourseWithdrawn(Guid EventId, DateTimeOffset OccurredAt, Guid CourseId, string Slug, Guid CourseVersionId, string Language)
FavoriteAdded(Guid EventId, DateTimeOffset OccurredAt, string UserId, Guid ContentId)
CourseFavoriteAdded(Guid EventId, DateTimeOffset OccurredAt, string UserId, Guid CourseId)
```

- `ContentType` to `article`, `audio` albo `video`. Wartości `lesson` już nie ma: lekcja to miejsce materiału w module kursu, nie typ
  materiału.
- `Experiences` i `Tags` to kody posortowane porządkowo; `Language` to język opublikowanej albo wycofanej wersji.
- `CoursePublished` wychodzi przy publikacji wersji kursu. Wersja wyparta przez nowszą publikację nie daje `CourseWithdrawn`
  (jak przy materiale); `CourseWithdrawn` wychodzi przy jawnym wycofaniu i, po jednym na język, przy usunięciu kursu.
- `FavoriteAdded` dotyczy wyłącznie materiału; dodanie kursu do ulubionych to osobny typ `CourseFavoriteAdded`. Usunięcie z ulubionych
  nie daje zdarzenia.

## Konsumenci Workera

Wspólne dla wszystkich kolejek Workera:

- kolejki kworum, nazwy kebab-case z prefiksem `materials-`, każda z exchange'em o tej samej nazwie związanym z exchange'ami
  typów, które konsumuje;
- **inbox**: odebrana wiadomość jest zapisywana (`materials.InboxState`, klucz `MessageId` + konsument) w transakcji komendy
  konsumenta, więc ta sama wiadomość dostarczona ponownie jest przetwarzana raz; zdarzenia publikowane przez komendę
  konsumenta zapisują się w tej samej transakcji i wychodzą po jej zatwierdzeniu;
- błąd techniczny (wyjątek: baza, przegrana współbieżność): ponowienia po 100 ms, 500 ms, 1 s i 5 s, potem kolejka
  `<kolejka>_error` (do monitorowania; naprawa: przeniesienie wiadomości z powrotem na kolejkę);
- porażka biznesowa komendy (np. wadliwa treść): ostrzeżenie w logu i potwierdzenie wiadomości (bez ponowień, bez `_error`);
- treść, której nie da się odczytać: MassTransit przenosi ją do `<kolejka>_error`.

### Indeks wyszukiwania: `materials-content-published`, `materials-content-withdrawn`, `materials-course-published`, `materials-course-withdrawn`

Własne zdarzenia `ContentPublished`, `ContentWithdrawn`, `CoursePublished` i `CourseWithdrawn` → komenda
`RefreshSearchDocument(subjectId, language)`, gdzie `subjectId` to `ContentId` albo `CourseId` ze zdarzenia. Komenda
uzgadnia dokument z obecnym stanem katalogu (wstawia, gdy materiał albo kurs jest opublikowany w języku, inaczej usuwa). Treść
zdarzenia służy tylko do wskazania materiału albo kursu i języka — dokument zawsze powstaje z bieżącego, zatwierdzonego stanu
(czysty tekst jest wtedy wyliczany z markdownu wersji), więc komenda jest idempotentna. Dokument ma klucz `id` (identyfikator
materiału albo kursu) i pole `kind` (`content` albo `course`). To zwykli konsumenci, z tą samą konfiguracją co pozostali (ponowienia, inbox, kolejka kworum).

- **Niedostępny Meilisearch:** klient HTTP silnika ma limity czasu i wyłącznik (Polly), konsument ponawia po 100 ms, 500 ms,
  1 s i 5 s, potem wiadomość trafia do kolejki `_error` swojego konsumenta (`materials-content-published_error`,
  `materials-content-withdrawn_error`, `materials-course-published_error`, `materials-course-withdrawn_error`).
  Zapis w Api nie zależy od silnika (zdarzenie czeka w outboxie).
- **Runbook po dłuższej awarii** (publikacje są rzadkie, więc nie ma osobnego mechanizmu odzyskiwania; źródłem prawdy jest SQL):
  1. W czasie awarii wyszukiwanie zwraca 503 `search_unavailable`.
  2. Po powrocie silnika wywołać pełną przebudowę indeksu: `POST /v1/editorial/search/reindex` (zakres
     `materials.search.reindex`).
  3. Opróżnić (purge) cztery kolejki `_error` indeksowania (materiałów i kursów) — przebudowa objęła już zawarte tam zmiany
     (indeksuje opublikowane materiały i kursy języka).
- Porażka komendy (np. brak zakresu przy źle skonfigurowanej tożsamości) jest logowana (EventId 301/302) i potwierdzana.

### `QuizCompleted` (serwis testów, D17): `materials-quiz-completed`

```text
QuizCompleted(Guid EventId, DateTimeOffset CompletedAt, string UserId, Guid QuizId,
              Guid? AttemptId = null, decimal? Score = null, string? Language = null)
```

- Nadawca publikuje na exchange `Materials.Contracts:QuizCompleted`. Materiały słuchają na kolejce **`materials-quiz-completed`**.
- Wymagane: `EventId` (niepusty), `UserId` (`sub` użytkownika, 1–64 znaki), `QuizId` (niepusty), `CompletedAt` (podany —
  brak pola daje `0001-01-01`, co jest odrzucane). Opcjonalnych materiały nie używają. Nadejście = zaliczenie (próg należy
  do serwisu testów).
- Idempotencja: ta sama wiadomość (ten sam `MessageId`) jest pomijana przez inbox; inna wiadomość o tym samym zaliczeniu (inne
  `EventId`), także przetwarzana równolegle, nie daje drugiego `ContentCompleted` ani `CourseCompleted` — zostaje
  najwcześniejszy czas zaliczenia, ukończenie materiału przechodzi raz.
- Wiadomość wadliwa (brak/pusty `EventId`, brak `CompletedAt`, pusty/za długi `UserId`, pusty `QuizId`): ostrzeżenie w logu
  (`invalid_message`) i potwierdzenie, bez ponowień. Błąd techniczny: ponowienia, potem `materials-quiz-completed_error`.

## Zdrowie

Sondy Kubernetes: każdy host rejestruje sprawdzenia i mapuje adresy wprost w swoim `Program.cs`. `sqlserver` i `storage`
to klasy `IHealthCheck` ze stałą `Name`; `rabbitmq` to wbudowane sprawdzenie magistrali MassTransit (nazwa nadana przez
`ConfigureHealthCheckOptions` w `MessagingModule`). Wszystkie adresy poza `/v1`, bez uwierzytelnienia, poza OpenAPI;
odpowiedź to tekst z samym stanem (bez opisów i wyjątków).

| Adres | Sonda | Api | Worker | BFF-y |
|---|---|---|---|---|
| `/health` | liveness | nic (proces) | nic (proces) | nic (proces) |
| `/healthz` | readiness | `sqlserver`, `storage` (gdy skonfigurowany) | `sqlserver`, `rabbitmq` (magistrala), `storage` (gdy skonfigurowany) | nic (żadnego serwisu) |

Kod: 200 albo 503.

- **Api** nie czeka na brokera (zapisy idą do outboxa; sprawdzenie `rabbitmq` jest zarejestrowane przez MassTransit, ale
  `/healthz` Api je pomija) ani na Meilisearch (bez silnika nie działa tylko wyszukiwanie: 503
  `search_unavailable`). Magazyn plików wpływa: `storage` przy każdym wywołaniu listuje kubełek, więc awaria magazynu albo
  brak kubełka wyłącza gotowość. Kubełek zakłada wdrożenie (np. Job Kubernetes albo hook Helm), nie serwis.
- **Worker** bez brokera nie ma czego robić (dostarcza outbox i konsumuje), więc magistrala jest w jego gotowości.
- **BFF-y** nie sprawdzają serwisu w gotowości: chwilowa niedostępność serwisu wyłączyłaby z rotacji wszystkie pody BFF-a
  naraz i klient dostałby błąd bramy zamiast 503 `downstream.unavailable`. Awarię serwisu obsługuje wyłącznik klienta serwisu
  (`docs/contracts/bff-materials.md`).

## Znane ograniczenia

- Dostarczanie „co najmniej raz” i eliminacja duplikatów po `MessageId` po stronie odbiorcy.
- Brak kolejności między transakcjami (patrz „Publikacja”).
- Wiadomości w kolejkach `_error` wymagają działania operatora; wadliwe `QuizCompleted` są tylko w logu (EventId 300).
- Awaria Meilisearch dłuższa niż ponowienia kończy się wiadomościami w `_error`; odzyskiwanie przez przebudowę indeksu
  (runbook wyżej).
