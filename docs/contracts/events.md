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
| `Materials.Worker` | Dostarcza outbox na brokera (usługa dostarczania MassTransit) i hostuje konsumentów z inboxem: indeksowanie wyszukiwania z własnych zdarzeń, `QuizCompleted` z serwisu testów. Komendy konsumentów działają jako tożsamość systemowa (wszystkie zakresy, bez `sub`). |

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
`ContentCompleted`, `ContentRated`, `FavoriteAdded`, `CourseEnrolled`, `CourseCompleted` (biblioteka).

## Konsumenci Workera

Wspólne dla wszystkich kolejek Workera:

- kolejki kworum, nazwy kebab-case z prefiksem `materials-`, każda z exchange'em o tej samej nazwie związanym z exchange'ami
  typów, które konsumuje;
- **inbox**: odebrana wiadomość jest zapisywana (`materials.InboxState`, klucz `MessageId` + konsument) w transakcji komendy
  konsumenta, więc ta sama wiadomość dostarczona ponownie jest przetwarzana raz; zdarzenia publikowane przez komendę
  konsumenta zapisują się w tej samej transakcji i wychodzą po jej zatwierdzeniu;
- błąd techniczny (wyjątek: baza, przegrana współbieżność): ponowienia po 100 ms, 500 ms, 1 s i 5 s, potem kolejka
  `<kolejka>_error` (do monitorowania; naprawa: przeniesienie wiadomości z powrotem na kolejkę); wyjątek: kolejka
  indeksowania wyszukiwania (niżej);
- porażka biznesowa komendy (np. wadliwa treść): ostrzeżenie w logu i potwierdzenie wiadomości (bez ponowień, bez `_error`);
- treść, której nie da się odczytać: MassTransit przenosi ją do `<kolejka>_error`.

### Indeks wyszukiwania: `materials-search-index`

Własne zdarzenia `ContentPublished` i `ContentWithdrawn` → komenda `RefreshSearchDocument(contentId, language)`, która
uzgadnia dokument z obecnym stanem katalogu (wstawia, gdy materiał jest opublikowany w języku, inaczej usuwa). Treść
zdarzenia służy tylko do wskazania materiału i języka — dokument zawsze powstaje z bieżącego, zatwierdzonego stanu.

- **Kolejność i duplikaty:** kolejka ma jednego aktywnego konsumenta w całym klastrze (RabbitMQ single active consumer,
  kolejka kworum) i przetwarza jedną wiadomość naraz. Uzgodnienia biegną więc po kolei, a każde czyta stan w chwili
  przetwarzania: ostatnie przetworzone widzi stan nie starszy niż ostatnia zmiana, więc powtórzona, spóźniona albo ponowiona
  wiadomość nie nadpisze nowszego dokumentu starszym. Kilka instancji Workera nie zmienia tego (pozostałe czekają w rezerwie).
- **Niedostępny Meilisearch** — wyłącznie mechanizmy bibliotek, bez własnych pętli:
  - klient HTTP silnika (`IHttpClientFactory` + `AddResilienceHandler`, Polly v8): limit czasu próby
    (`Meilisearch:RequestTimeout`) i całości (2 × próba), ponowienia tylko odczytów (`GET`, `POST /multi-search`) i
    **wyłącznik** (≥ 50% błędów przejściowych przy ≥ 10 żądaniach w 30 s otwiera go na 15 s). Przy otwartym wyłączniku
    próby konsumenta kończą się od razu zamiast czekać na limity czasu;
  - konsument (`UseMessageRetry` → `Exponential`): ponowienia w procesie od 100 ms, rosnące wykładniczo (z rozrzutem) do
    1 min, 20 ponowień — łącznie ok. 13 min. Wiadomość czeka na czele kolejki (niepotwierdzona, każda próba w nowej
    transakcji inboxa), następne czekają za nią; awaria lub restart silnika krótsze niż ok. 13 min leczą się same i nic nie
    trafia do `materials-search-index_error`;
  - **kill switch** MassTransit (`UseKillSwitch`, tylko `SearchUnavailableException`): gdy awaria przekroczy budżet
    ponowień, pierwsza porażka zatrzymuje kolejkę na 1 min (potem próbny restart). Do `_error` trafia wtedy ta jedna
    wiadomość, a reszta kolejki czeka na brokerze zamiast przepalać własne ponowienia. Naprawa: przeniesienie wiadomości z
    `_error` z powrotem albo przebudowa indeksu (`POST /v1/editorial/search/reindex`).

  Opóźnione albo planowane ponowne dostarczenie (`UseDelayedRedelivery`, `UseScheduledRedelivery` z
  `AddDelayedMessageScheduler`) nie jest używane: na RabbitMQ oba wymagają wtyczki `rabbitmq_delayed_message_exchange`,
  której obraz brokera (`rabbitmq:4`, compose i testy) nie ma, a harmonogram w pamięci gubiłby wiadomości przy restarcie
  poda. Ponowne dostarczenie odkłada też wiadomość na koniec kolejki — poprawności indeksu by to nie naruszyło (uzgodnienie
  czyta bieżący stan), ale kolejność z kolejki przestałaby być widoczna w logach.
- **`consumer_timeout` RabbitMQ (domyślnie 30 min):** budżet ok. 13 min dotyczy wiadomości na czele kolejki, ale kolejne,
  już pobrane (prefetch) i niepotwierdzone, starzeją się równolegle. Kill switch zatrzymuje kolejkę po wyczerpaniu budżetu
  pierwszej wiadomości i oddaje pobrane wiadomości brokerowi, więc przy długiej awarii nie czekają one bez potwierdzenia.
  Gdyby broker mimo to zamknął kanał, oddaje wiadomości do kolejki (konsument łączy się ponownie, nic nie ginie).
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

Sondy Kubernetes: adresy i znaczniki w jednym miejscu na rodzinę hostów — `Materials.Infrastructure.HealthTags` (Api i
Worker) i `Bff.Common.Hosting.BffHealth` (BFF-y). Wszystkie poza `/v1`, bez uwierzytelnienia, bez limitów żądań, poza
OpenAPI. Api odpowiada `{"status": …, "checks": {nazwa: stan}}` bez opisów i wyjątków; Worker i BFF-y — tekstem z samym
stanem.

| Adres | Sonda | Api | Worker | BFF-y |
|---|---|---|---|---|
| `/health/live` | liveness | nic (proces) | nic (proces) | nic (proces) |
| `/health/ready` | readiness | `sqlserver`, `storage` (gdy skonfigurowany) | `sqlserver`, `rabbitmq` (magistrala), `storage` (gdy skonfigurowany) | nic (żadnego serwisu) |
| `/health/startup` | startup | `migrations` (schemat zmigrowany) | `migrations` | brak — gotowość obejmuje start |
| `/health` | monitoring | `sqlserver`, `migrations`, `storage`, `meilisearch`, `rabbitmq` | to samo | — |

Kod: 200 albo 503 (Api: 503 także przy stanie zdegradowanym).

- **Api** nie czeka na brokera (zapisy idą do outboxa) ani na Meilisearch (bez silnika nie działa tylko wyszukiwanie: 503
  `search_unavailable`). Magazyn plików wpływa: `storage` przy każdym wywołaniu listuje kubełek, więc awaria magazynu albo
  brak kubełka wyłącza gotowość. Kubełek zakłada wdrożenie (np. Job Kubernetes albo hook Helm), nie serwis.
- **Worker** bez brokera nie ma czego robić (dostarcza outbox i konsumuje), więc magistrala jest w jego gotowości.
- **Startup:** serwis nigdy nie migruje bazy sam (Migrator albo skrypt DBA), więc pod nie dostaje ruchu, dopóki schemat nie
  ma wszystkich migracji jego wersji; liveness w tym czasie nie restartuje poda.
- **BFF-y** nie sprawdzają serwisu w gotowości: chwilowa niedostępność serwisu wyłączyłaby z rotacji wszystkie pody BFF-a
  naraz i klient dostałby błąd bramy zamiast 503 `downstream.unavailable`. Awarię serwisu obsługuje wyłącznik klienta serwisu
  (`docs/contracts/bff-materials.md`). BFF nic nie robi przy starcie poza walidacją opcji, więc nie ma sondy startup.

## Znane ograniczenia

- Dostarczanie „co najmniej raz” i eliminacja duplikatów po `MessageId` po stronie odbiorcy.
- Brak kolejności między transakcjami (patrz „Publikacja”).
- Wiadomości w kolejkach `_error` wymagają działania operatora; wadliwe `QuizCompleted` są tylko w logu (EventId 300).
- Awaria Meilisearch dłuższa niż ok. 13 min kończy się jedną wiadomością w `_error` na każde zadziałanie kill switcha;
  reszta kolejki czeka (patrz wyżej).
