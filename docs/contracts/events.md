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
- `MessageId` koperty = identyfikator wiersza outboxa. Dostarczanie jest „co najmniej raz” (np. ponowienie po utraconym
  potwierdzeniu): odbiorca eliminuje duplikaty po `MessageId` albo po `eventId` z treści.
- Broker niedostępny: publikacja kończy się błędem po `RabbitMq:PublishTimeout`, wiersz zostaje niewysłany, dispatcher
  ponawia go z narastającą przerwą. Żądania HTTP, które zapisują zdarzenia, od brokera nie zależą.

## Topologia — na czym polegają inne serwisy

| Element | Nazwa | Uwagi |
|---|---|---|
| Exchange typu wiadomości | `Materials.Contracts:<Nazwa>` np. `Materials.Contracts:ContentPublished` | fanout, trwały; nazwa stała (nie zależy od przestrzeni nazw CLR) i taka sama, jaką domyślnie wyliczy MassTransit odbiorcy dla typu `Materials.Contracts.<Nazwa>`. Odbiorca wiąże z nim własną kolejkę. |
| Typ w kopercie | `urn:message:Materials.Contracts:<Nazwa>` | |

Publikowane typy: `ContentPublished`, `ContentWithdrawn`, `CoursePublished`, `CourseWithdrawn` (Katalog); `ContentOpened`,
`ContentCompleted`, `ContentRated`, `FavoriteAdded`, `CourseEnrolled`, `CourseCompleted` (Aktywność).

## Konsumowane: `QuizCompleted` (serwis testów, D17)

```text
QuizCompleted(Guid EventId, DateTimeOffset CompletedAt, string UserId, Guid QuizId,
              Guid? AttemptId = null, decimal? Score = null, string? Language = null)
```

- Nadawca publikuje na exchange `Materials.Contracts:QuizCompleted`. Materiały słuchają na kolejce
  **`materials-quiz-completed`** (z exchange'em o tej samej nazwie, związanym z exchange'em typu).
- Wymagane: `EventId`, `UserId` (`sub` użytkownika, do 64 znaków), `QuizId`, `CompletedAt`. Opcjonalnych materiały nie używają.
  Nadejście = zaliczenie (próg należy do serwisu testów).
- Idempotencja: ta sama wiadomość (albo inne `EventId` tego samego zaliczenia) nie daje drugiego `ContentCompleted` ani
  `CourseCompleted` — zostaje najwcześniejszy czas zaliczenia, ukończenie materiału przechodzi raz.
- Błąd techniczny (np. baza chwilowo niedostępna, przegrana współbieżność): ponowienia wg `RabbitMq:Retry*`, potem
  kolejka **`materials-quiz-completed_error`**. Wiadomość wadliwa (pusty/za długi `UserId`, pusty `QuizId`, treść nie do
  odczytania) trafia do `materials-quiz-completed_error` od razu, bez ponowień. Konsument pracuje dalej.

## Zdrowie

`/health/ready` sprawdza SQL Server, Meilisearch i — przy `Events:Transport=rabbitmq` — połączenie magistrali
(`rabbitmq`); stan zdegradowany albo niezdrowy → 503. `/health/live` nie sprawdza zależności. `/health` — wszystkie
sprawdzenia (adres sprzed R5). Wszystkie poza `/v1`, bez uwierzytelnienia, poza OpenAPI.
