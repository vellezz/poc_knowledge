# Zdarzenia serwisu materiałów na magistrali (RabbitMQ)

Obowiązuje od zadania R5. Kontrakty to rekordy z projektu `src/Services/Materials/Materials.Contracts` (pakiet `Materials.Contracts`, bez
zależności). Transport: MassTransit 8.5 na RabbitMQ; serializacja MassTransit (koperta JSON, `application/vnd.masstransit+json`,
pola camelCase).

## Wybór transportu i konfiguracja

| Klucz | Wartość domyślna | Znaczenie |
|---|---|---|
| `Events:Transport` | `none` | `none` — bez brokera (kanał transportu outboxa tylko oznacza wiadomości jako dostarczone; działają subskrybenci w procesie, np. indeks wyszukiwania); `rabbitmq` — MassTransit na RabbitMQ. Inna wartość zatrzymuje start. |
| `RabbitMq:Host` | brak | wymagany przy `rabbitmq` (bez niego start się nie uda) |
| `RabbitMq:Port` | `5672` | |
| `RabbitMq:VirtualHost` | `/` | |
| `RabbitMq:Username`, `RabbitMq:Password` | brak (domyślne klienta) | sekret: tylko zmienne środowiskowe / magazyn sekretów (`RabbitMq__Password`), nigdy plik w repozytorium |
| `RabbitMq:UseSsl` | `false` | |
| `RabbitMq:PublishTimeout` | `00:00:10` | najdłuższe oczekiwanie na potwierdzenie publikacji przez brokera; krótsze niż `Outbox:DeliveryTimeout` (30 s) |
| `RabbitMq:RetryLimit` | `3` | ponowienia konsumenta po błędzie technicznym |
| `RabbitMq:RetryInitialInterval` | `00:00:01` | odstęp pierwszego ponowienia |
| `RabbitMq:RetryIntervalIncrement` | `00:00:02` | przyrost odstępu (1 s, 3 s, 5 s) |

Lokalnie: `docker compose up -d rabbitmq`, potem np. `Events__Transport=rabbitmq`, `RabbitMq__Host=localhost`,
`RabbitMq__Username=guest`, `RabbitMq__Password=guest`.

## Publikacja (outbox → broker)

- Zdarzenia zapisuje się do outboxa kontekstu (`catalog`, `activity`) w tej samej transakcji co zmianę danych. Dispatcher
  outboxa dostarcza każdy wiersz **dwoma niezależnymi kanałami**, każdy z własnym stanem w wierszu:
  - **transport** (broker; kolumna `…_published_at`) — wiadomości wychodzą w kolejności `(CreatedAt, Id)` w obrębie źródła;
    wiersz jest oznaczany jako dostarczony do brokera **dopiero po potwierdzeniu brokera** (publisher confirms), następna
    wiadomość źródła wychodzi po poprzedniej;
  - **subskrybenci w procesie** (np. indeksowanie wyszukiwania Katalogu; kolumna `…_handled_at`) — też w kolejności, co
    najmniej raz. Gdy żaden subskrybent nie obsługuje typu (np. zdarzenia Aktywności), kanał kończy się od razu.
  Wiersz jest skończony (`…_sent_at`), gdy dostarczyły go oba kanały. Błąd w jednym kanale zatrzymuje tylko ten kanał
  tego źródła (od wiersza, który zawiódł) i jest ponawiany z narastającą przerwą (najwyżej 60 s); drugi kanał działa dalej.
  Partie obu kanałów źródła biorą tę samą blokadę `sp_getapplock` (jeden dispatcher na źródło w całym klastrze).
- `MessageId` koperty = identyfikator wiersza outboxa. Dostarczanie jest „co najmniej raz”. **Odbiorca musi eliminować
  duplikaty po `MessageId`** (albo po `eventId` z treści). Duplikat powstaje tylko wtedy, gdy broker przyjął publikację, ale
  dispatcher się o tym nie dowiedział albo nie zdążył tego zapisać: publikacja przekroczyła `RabbitMq:PublishTimeout` (albo
  zerwało się połączenie) przed potwierdzeniem, a broker przyjął ją później; albo zapis znacznika po potwierdzeniu nie
  doszedł do skutku (np. awaria bazy). Wtedy wiersz zostaje w kanale transportu i wychodzi ponownie, z tym samym
  `MessageId`. Awaria subskrybenta w procesie (np. niedostępny Meilisearch) **nie** powoduje ponownych publikacji.
- Broker niedostępny: publikacja kończy się błędem po `RabbitMq:PublishTimeout`, wiersz czeka w kanale transportu,
  dispatcher ponawia go z narastającą przerwą, a następne wiadomości tego źródła czekają na brokera (kolejność). Żądania
  HTTP, które zapisują zdarzenia, od brokera nie zależą, a zdarzenia Katalogu **docierają do indeksu wyszukiwania jak
  zwykle**. Po powrocie brokera zaległe wiadomości wychodzą w kolejności, każda raz (poza przypadkiem utraconego
  potwierdzenia opisanym wyżej). Jedyny wpływ awarii brokera na kanał subskrybentów: gdy przypada próba publikacji (przy
  ustalonej awarii najwyżej raz na ~60 s), kanał subskrybentów tego źródła czeka na jej koniec (najwyżej
  `RabbitMq:PublishTimeout`), bo partie obu kanałów źródła wykonują się po kolei pod jedną blokadą.
- **Nie ma powtórki historii.** Publikacja na exchange, z którym nie jest związana żadna kolejka, jest przez brokera
  potwierdzona i przepada (wiersz outboxa jest oznaczony jako dostarczony do brokera). Odbiorca musi zadeklarować i związać swoją kolejkę
  (trwałą) **zanim** zacznie polegać na zdarzeniach; zdarzeń sprzed powiązania nie dostanie.

## Topologia — na czym polegają inne serwisy

| Element | Nazwa | Uwagi |
|---|---|---|
| Exchange typu wiadomości | `Materials.Contracts:<Typ>` np. `Materials.Contracts:ContentPublished` | fanout, trwały. Nazwę ustala nasz formater (`MessagingTopology`) z nazwy typu, więc nie zmieni się przy przeniesieniu typu do innej przestrzeni nazw CLR; jest taka sama, jaką domyślnie wyliczy MassTransit odbiorcy dla `Materials.Contracts.<Typ>`. Odbiorca wiąże z nim własną kolejkę. |
| Typ w kopercie (`messageType`) | `urn:message:Materials.Contracts:<Typ>` | Wylicza go MassTransit z **przestrzeni nazw i nazwy typu CLR**. Dlatego przestrzeń nazw `Materials.Contracts` i nazwy typów są zamrożone jako część kontraktu (zmiana nazwy to nowy kontrakt). |

Oba zestawy nazw dla każdego kontraktu są zapisane literałami w teście `ContractTopologyTests`: zmiana nazwy lub przeniesienie
typu (albo nowy kontrakt bez wpisu) łamie testy.

Publikowane typy: `ContentPublished`, `ContentWithdrawn`, `CoursePublished`, `CourseWithdrawn` (Katalog); `ContentOpened`,
`ContentCompleted`, `ContentRated`, `FavoriteAdded`, `CourseEnrolled`, `CourseCompleted` (Aktywność).

## Konsumowane: `QuizCompleted` (serwis testów, D17)

```text
QuizCompleted(Guid EventId, DateTimeOffset CompletedAt, string UserId, Guid QuizId,
              Guid? AttemptId = null, decimal? Score = null, string? Language = null)
```

- Nadawca publikuje na exchange `Materials.Contracts:QuizCompleted`. Materiały słuchają na kolejce
  **`materials-quiz-completed`** (z exchange'em o tej samej nazwie, związanym z exchange'em typu).
- Wymagane: `EventId` (niepusty), `UserId` (`sub` użytkownika, 1–64 znaki), `QuizId` (niepusty), `CompletedAt` (podany —
  brak pola daje `0001-01-01`, co jest odrzucane). Opcjonalnych materiały nie używają. Nadejście = zaliczenie (próg należy
  do serwisu testów).
- Idempotencja: ta sama wiadomość (albo inne `EventId` tego samego zaliczenia), także przetwarzane równolegle, nie daje
  drugiego `ContentCompleted` ani `CourseCompleted` — zostaje najwcześniejszy czas zaliczenia, ukończenie materiału przechodzi raz.
- Błąd techniczny (np. baza chwilowo niedostępna, przegrana współbieżność): ponowienia wg `RabbitMq:Retry*`, potem
  kolejka **`materials-quiz-completed_error`**. Wiadomość wadliwa (brak/pusty `EventId`, brak `CompletedAt`, pusty/za długi
  `UserId`, pusty `QuizId`, treść nie do odczytania) trafia do `materials-quiz-completed_error` od razu, bez ponowień.
  Konsument pracuje dalej.

## Zdrowie

Wszystkie poza `/v1`, bez uwierzytelnienia, poza OpenAPI; odpowiedź `{"status": …, "checks": {nazwa: stan}}` bez opisów
i wyjątków.

| Adres | Przeznaczenie | Sprawdza | Kod |
|---|---|---|---|
| `/health/live` | liveness | nic (proces) | 200, dopóki proces odpowiada |
| `/health/ready` | readiness | SQL Server — baza obu kontekstów (`sqlserver-catalog`, `sqlserver-activity`) | 200 / 503 |
| `/health` | monitoring | SQL Server, Meilisearch (`meilisearch`), RabbitMQ (`rabbitmq`, tylko przy `Events:Transport=rabbitmq`) | 503, gdy którekolwiek jest niezdrowe albo zdegradowane; inaczej 200 |

Broker i Meilisearch nie wpływają na gotowość: zapisy idą do outboxa, a bez silnika nie działa tylko wyszukiwanie.

## Znane ograniczenia

- Ograniczenie z R5 („jeden stan dostarczenia na wiersz outboxa”: awaria brokera wstrzymywała indeks wyszukiwania,
  a awaria Meilisearch powodowała ponowne publikacje) zostało usunięte w R5b — kanały transportu i subskrybentów mają
  osobne stany i osobne ponawianie (patrz „Publikacja”). Nadal obowiązuje: dostarczanie „co najmniej raz” i eliminacja
  duplikatów po `MessageId` po stronie odbiorcy.
