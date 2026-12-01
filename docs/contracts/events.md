# Zdarzenia serwisu materiałów na magistrali (RabbitMQ)

Obowiązuje od zadania R5. Kontrakty to rekordy z projektu `src/Materials.Contracts` (pakiet `Materials.Contracts`, bez
zależności). Transport: MassTransit 8.5 na RabbitMQ; serializacja MassTransit (koperta JSON, `application/vnd.masstransit+json`,
pola camelCase).

## Wybór transportu i konfiguracja

| Klucz | Wartość domyślna | Znaczenie |
|---|---|---|
| `Events:Transport` | `none` | `none` — bez brokera (wiadomości z outboxa są oznaczane jako wysłane, tylko subskrybenci w procesie, np. indeks wyszukiwania); `rabbitmq` — MassTransit na RabbitMQ. Inna wartość zatrzymuje start. |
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
  outboxa (blokada `sp_getapplock` na źródło) wysyła je w kolejności `(CreatedAt, Id)` w obrębie źródła i oznacza wiersz jako
  wysłany **dopiero po potwierdzeniu brokera** (publisher confirms); następna wiadomość źródła wychodzi po poprzedniej.
- `MessageId` koperty = identyfikator wiersza outboxa. Dostarczanie jest „co najmniej raz”. **Odbiorca musi eliminować
  duplikaty po `MessageId`** (albo po `eventId` z treści). Duplikaty powstają nie tylko po utraconym potwierdzeniu:
  - publikacja przekroczyła `RabbitMq:PublishTimeout`, ale broker przyjął ją później — dispatcher wyśle wiersz ponownie;
  - publikacja się udała, a zawiódł subskrybent w procesie (np. indeksowanie wyszukiwania przy niedostępnym Meilisearch) —
    wiersz zostaje niewysłany i **każdy przebieg ponowienia publikuje tę samą wiadomość ponownie** (z narastającą przerwą,
    w stanie ustalonym mniej więcej co 60 s), dopóki subskrybent nie zadziała. Dotyczy zdarzeń Katalogu.
- Broker niedostępny: publikacja kończy się błędem po `RabbitMq:PublishTimeout`, wiersz zostaje niewysłany, dispatcher
  ponawia go z narastającą przerwą, a następne wiadomości tego źródła czekają. Żądania HTTP, które zapisują zdarzenia, od
  brokera nie zależą. Skutek uboczny: w tym czasie zdarzenia Katalogu **nie docierają też do indeksu wyszukiwania** (patrz
  „Znane ograniczenia”), więc wyszukiwanie pokazuje stan sprzed awarii, dopóki broker nie wróci.
- **Nie ma powtórki historii.** Publikacja na exchange, z którym nie jest związana żadna kolejka, jest przez brokera
  potwierdzona i przepada (wiersz outboxa jest oznaczony jako wysłany). Odbiorca musi zadeklarować i związać swoją kolejkę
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

## Znane ograniczenia i otwarte decyzje

- **Jeden stan dostarczenia na wiersz outboxa.** Dispatcher dostarcza wiadomość najpierw do transportu (broker), potem do
  subskrybentów w procesie (indeksowanie wyszukiwania), i dopiero wtedy oznacza wiersz jako wysłany. Skutki: (1) przy
  niedostępnym brokerze indeks wyszukiwania nie dostaje zdarzeń Katalogu przez cały czas awarii; (2) przy niedostępnym
  Meilisearch ta sama wiadomość jest publikowana na brokera przy każdym przebiegu ponowienia (ten sam `MessageId`).
  Właściwa poprawka: osobny stan dostarczenia dla transportu i dla subskrybentów (np. osobne kolumny/wiersze „wysłano do
  brokera” i „przetworzono w procesie”), co wymaga **zmiany schematu** obu tabel outboxa. **Decyzja otwarta** (do podjęcia
  przez właściciela produktu/architekta); do tego czasu odbiorcy muszą eliminować duplikaty po `MessageId`.
