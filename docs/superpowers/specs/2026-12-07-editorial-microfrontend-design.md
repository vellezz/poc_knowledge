# Mikrofrontend panelu redakcyjnego (Angular): materiały, kursy, media

## Cel

Redaktor edytuje materiały, kursy i pliki mediów w panelu osadzonym w innej aplikacji (host). Panel rozmawia wyłącznie z
Admin BFF. Ekrany według makiet „Makiety aplikacji – mental i fizjo” (plansze `Panel`, `PanelEdytor`, `PanelKurs`,
`PanelMedia`).

- W zakresie: lista materiałów, edytor materiału (WYSIWYG z bocznym panelem: element, materiał, ukończenie, co dalej),
  lista i edytor kursu (moduły, lekcje, gotowość języków, treść kursu), media (lista, wgrywanie, teksty per język,
  napisy, gdzie użyto, usuwanie).
- Poza pierwszym zakresem (decyzja użytkownika): recenzja i porównanie wersji, tłumaczenie blok po bloku, słowniki. Przejścia
  obiegu (wyślij do recenzji, opublikuj kurs) są dostępne jako przyciski akcji.
- Antycele: logowanie w panelu, własny magazyn stanu, RxJS w kodzie panelu.

Zmiana 2026-12-19: projekt uzgodniony z obecnym API (kursy, rejestr mediów, dostawcy magazynu, Vimeo) i z makietami.
Doszły zmiany w API, bez których panel nie powstanie, oraz wideo, stany plików i podgląd.

Zmiana po przeglądzie braków panelu (decyzja użytkownika): w zakresie są też słowniki, porównanie wersji, usuwanie materiałów i
kursów, porzucanie szkicu, starsze wersje, potwierdzanie tłumaczeń, filtry i liczniki tego, co czeka, oraz autozapis. Opis w
sekcji „Uzupełnienie po przeglądzie”. Poza zakresem zostaje tłumaczenie blok po bloku.

## Decyzje użytkownika

- Osadzenie: **iframe**. Host wstawia `<iframe>` z adresem panelu i przekazuje token przez `postMessage`.
- Edytor: **Tiptap (ProseMirror)** z własnymi węzłami bloków, odczytem z `bodyJson` i własnym zapisem rozszerzonego markdownu.
- Angular: sygnały, `resource`, `computed`; bez RxJS; `effect` tylko do efektów ubocznych poza Angularem (synchronizacja
  z edytorem Tiptap, `postMessage`, tytuł strony), nigdy do przepisywania stanu między sygnałami.

## Architektura

- Projekt `src/Web/materials-editorial` (Angular 22, standalone, zoneless, Vitest), obraz Docker na
  `nginxinc/nginx-unprivileged` serwujący statyczne pliki; `config.json` z adresem Admin BFF i listą originów hosta,
  podmieniany w k8s bez przebudowy.
- Klient API: typy generowane z dokumentu OpenAPI Admin BFF (`openapi-typescript`, dokument commitowany w
  `src/Web/materials-editorial/openapi/admin-bff.json`), wywołania przez `openapi-fetch` (natywny `fetch`, bez
  `HttpClient` i RxJS). Odczyty jako `resource()` z `AbortSignal`; zapisy jako metody `async` w usługach.
  Odstępstwo od ADR-0009 wzorca (ng-openapi-gen generuje Observable): generujemy z tego samego kontraktu, ale bez RxJS.
  Dokument BFF-a nie opisuje ciała multipart, więc wgranie pliku i napisów to własne wywołania `fetch` z `FormData`.
- Serwer panelu ogranicza osadzanie nagłówkiem `Content-Security-Policy: frame-ancestors` do tych samych originów, co
  `hostOrigins`.
- Node w wersji wymaganej przez Angulara 22 (dla 22.3: co najmniej 22.22.3).

### Zmiany w API przed panelem

Każda zmiana serwisu to także odświeżony dokument OpenAPI, klienci BFF-ów i kontrakty w `docs/contracts`.

| Gdzie | Zmiana | Po co |
|---|---|---|
| Admin BFF | CORS dla originów panelu z `Cors:AllowedOrigins` (pusta lista = brak CORS), przed uwierzytelnieniem: zapytanie wstępne nie ma tokenu i dziś dostaje 401 | przeglądarka nie połączy się bez tego |
| Admin BFF | `POST /v1/media/resolve` `{ codes, language, purpose }`, przekazanie do rejestru; adresy względne (DFS) zamieniane na bezwzględne, jak w BFF-ach czytelnika (`PublicBaseUrl`) | podgląd plików i napisów |
| Admin BFF | `GET`, `HEAD /v1/media/content/{klucz}`, jak w BFF-ach czytelnika | podgląd przy DFS |
| CIAM, `DevToken` | konta redakcji dostają też zakres `media.access`, którego wymaga `resolve`; rejestr bez zmian | jw. |
| Materiały | `GET /v1/editorial/contents`: filtry `type` i `experience`; w pozycji każda wersja ma też `experiences`, `reviewDueAt` i `isStale` | lista z makiety |
| Materiały | `GET /v1/editorial/course-versions/{id}`: lekcja ma też `type` i `versions` (język, stan, tytuł) | tytuły lekcji i gotowość języków bez pytania o każdy materiał |
| Materiały | `GET /v1/editorial/where-used`: pozycja ma też `title` (tytuł wersji, dla osoby jej nazwisko) | „gdzie użyto” |
| Rejestr mediów | `GET /v1/media`: parametr `q`, szuka w oryginalnej nazwie pliku | wybór pliku do treści |

Liczniki nad listą materiałów, filtry „nieaktualne tłumaczenia” i „po terminie przeglądu” oraz oznaczenia „brak opisu” i
„nieużywany” na liście mediów doszły później (kontrakt: `docs/contracts/bff-materials.md`, „Braki panelu redakcyjnego”).

### Protokół postMessage

| Kierunek | Wiadomość | Znaczenie |
|---|---|---|
| panel → host | `{ type: "materials-editorial:ready" }` | panel wstał i czeka na token |
| host → panel | `{ type: "materials-editorial:token", token: "<jwt>" }` | token (także odświeżony) |
| panel → host | `{ type: "materials-editorial:token-expired" }` | BFF odpowiedział 401; panel ponawia żądanie po nowym tokenie |

- Panel przyjmuje wiadomości tylko od `window.parent` i tylko z originów z `config.json` (`hostOrigins`); sam wysyła z
  `targetOrigin` równym originowi hosta, nigdy `*`.
- Token trzymany tylko w pamięci (sygnał), nie w `localStorage`.
- Uruchomienie bez hosta (lokalnie): gdy `config.json` ma `devTokenUrl`, panel pobiera token z `GET /dev/token` Admin BFF.
- Nawigacja wewnątrz panelu: router Angulara z hash URL-ami (iframe nie zależy od konfiguracji serwera hosta).

### Edytor treści

- Model: dokument Tiptap ↔ rozszerzony markdown z `docs/spec/materials-domain.md` (sekcje „Format treści” i „Dozwolone
  elementy składni”). Czyste funkcje TypeScript, testowane tabelą przypadków i testem
  „treść → dokument → markdown” na przykładzie ze specyfikacji (bez strat, z zachowaniem `{#id}`). Własny jest tylko zapis do
  markdownu; treść panel czyta z `bodyJson` wersji (zmiana z 2026-12-19), bo serwis już ją rozłożył i drugi parser tego samego
  formatu mógłby się z nim rozejść.
- Węzły: nagłówki 2–5, akapit, listy (2 poziomy), cytat, linia, obraz `media:`, tabela do 3 kolumn oraz 15 bloków
  specjalnych (`callout`, `quote`, `steps`, `takeaways`, `checklist`, `expandable`, `faq`, `gallery`, `video`, `audio`,
  `stat`, `attachment`, `content`, `link`, `embed`). Znaczniki w tekście: pogrubienie, kursywa, link (`https:`,
  `content:`, `cite:`, `term:`).
- Walidacja ostateczna zostaje na serwerze; błędy zapisu (`validation_failed` z `errors[]`) pokazywane przy przycisku
  zapisu i, gdy wskazują blok po id, przy bloku.
- Kurs używa tego samego edytora bez `checklist` i `cite:`.
- Zapis: przycisk „Zapisz” (PUT wersji z `rowVersion` w `If-Match`); konflikt 409 → komunikat z opcją przeładowania. Bez
  autozapisu w tym etapie. Serwer dopisuje brakujące id bloków, więc po zapisie edytor przejmuje `bodyMarkdown` i
  `rowVersion` z odpowiedzi; na czas zapisu edycja jest zablokowana. Przejście obiegu też zwraca nowe `rowVersion`.
- Edytować da się tylko szkic; wersja w innym stanie jest do odczytu.
- Media w treści: wybór pliku z rejestru (okno z listą, wyszukiwaniem po nazwie i wgrywaniem), kod wstawiany do węzła.
  Wgranie z edytora podaje `contentId` albo `courseId`, żeby plik trafił do katalogu materiału albo kursu, a nie do `shared/`.
- `embed`, „co dalej” i wymagane quizy: kod quizu, ćwiczenia, testu i narzędzia redaktor wpisuje ręcznie (22 znaki), bo ich
  serwisów jeszcze nie ma.

### Pliki

- **Wgranie** obrazu, audio i załącznika: `POST /v1/media`. **Wideo**: `POST /v1/media/videos`, potem plik prosto na `uploadUrl`
  protokołem tus (`tus-js-client`), z postępem i bez tokenu. Wysyłka przerwana zamknięciem panelu nie jest wznawiana;
  redaktor usuwa pozycję i wgrywa plik ponownie, a porzuconą rejestr sam usunie. 422 `video_not_supported` → komunikat, że
  wideo jest w tym wdrożeniu wyłączone; 503 `retry_later` → „spróbuj za chwilę”.
- **Stan**: `pending`, `uploading`, `processing`, `ready`, `failed` przy pliku na liście, w szczegółach i w węźle edytora. Dla
  widocznego pliku w drodze panel pyta `GET /v1/media/{code}` co 10 s, do `ready` albo `failed`. Niegotowy plik można wstawić do
  treści; zablokuje dopiero publikację.
- **Podgląd**: adresy z `resolve` w języku edytowanej wersji, zbiorczo dla plików na ekranie, pobierane ponownie po `expiresAt`;
  nie są nigdzie zapisywane. Obraz i załącznik z `purpose: view`. Audio i wideo z `purpose: download`: wtedy z Vimeo przychodzi
  MP4, który odtwarza zwykły element `<video>`, bez biblioteki HLS.
- **Napisy** czyta przeglądarka z adresu magazynu, więc przy S3 i Azure Blob magazyn musi mieć CORS (`GET`) dla originu panelu.

## Ekrany

- **Materiały**: lista z wyszukiwaniem i filtrami typu, experience, stanu i języka; stan wersji per język (z oznaczeniem
  nieaktualnego tłumaczenia), experience, termin przeglądu, „Nowy materiał” (wybór typu → utworzenie → edytor).
- **Edytor materiału**: tytuł, przełącznik języka (wersje materiału; „dodaj język” tworzy wersję), stan i numer wersji,
  zapis, akcje obiegu dozwolone w stanie (np. wyślij do recenzji), nowa wersja z opublikowanej. Każda akcja przyjmuje
  komentarz, a odrzucenie go wymaga. Brak uprawnienia (403) to komunikat. Odmowa publikacji pokazuje powód: brak experience
  albo warunku ukończenia, błędy treści, `missing_media` i `media_not_ready` z listą plików. Boczny panel: Element
  (ustawienia zaznaczonego bloku), Materiał (experience, tagi, poziom, autorzy i recenzent, źródła, offline, termin
  przeglądu), Ukończenie (próg czytania, wymagane quizy), Co dalej (lista pozycji).
- **Kursy**: lista; edytor kursu: moduły i lekcje (dodaj z listy materiałów, przesuń, usuń), gotowość języków
  (wyliczana ze stanów wersji lekcji w odpowiedzi kursu), publikacja przez przejście obiegu, ustawienia i treść kursu w edytorze.
- **Media**: lista z filtrem rodzaju, wyszukiwaniem i stanem pliku, wgrywanie (także wideo), podgląd, teksty per język (alt,
  podpis, transkrypcja), napisy dla audio i wideo, „gdzie użyto” z tytułami, usuwanie (blokada 409 `media_in_use` pokazana z listą użyć).

## Uzupełnienie po przeglądzie

- **Uprawnienia**: panel czyta zakresy z tokenu i pokazuje tylko dozwolone akcje. To wyłącznie wygoda: rozstrzygają serwisy.
  Token, którego nie da się odczytać, niczego nie ukrywa.
- **Wersje**: lista wszystkich wersji języka w pasku edytora; wycofać można też wersję opublikowaną, nad którą czeka szkic. Szkic
  można porzucić, jeśli nie jest jedyną wersją; cały materiał i kurs usuwa się z listy albo z menu „Więcej”.
- **Nieaktualne tłumaczenie**: panel prowadzi do porównania wersji źródłowych; w szkicu tłumaczenia redaktor potwierdza, że jest
  aktualne.
- **Porównanie wersji** (`/materials/{id}/compare?left=&right=`, tak samo kursy): ustawienia i treść blok po bloku, ze zmienionymi
  słowami; domyślnie tylko zmiany. Liczy je panel z dwóch odczytów wersji.
- **Listy**: materiał opublikowany z nowszym szkicem pokazuje oba stany; filtry języka, nieaktualnych tłumaczeń i terminu
  przeglądu z licznikami. Filtry żyją w pamięci panelu, więc zostają po powrocie z edytora.
- **Autozapis**: szkic zapisuje się 20 s po ostatniej zmianie. Nieudany autozapis widać w pasku; powód pokazuje „Zapisz”.
- **Podgląd**: ta sama treść bez edycji, w szerokości telefonu, z tytułem i streszczeniem. Wygląd przybliżony, aplikacja ma własny.
- **Słowniki** (tagi, pojęcia, osoby): jeden kod, teksty per język, zdjęcie osoby z rejestru mediów; używanej pozycji serwis nie
  pozwala usunąć.
- **Media**: pytanie przed utratą niezapisanych tekstów; oznaczenia „brak opisu” i „nieużywany”.
- Historia wersji pokazuje identyfikator konta, bo serwis nie ma katalogu użytkowników; nazwa wymagałaby danych z CIAM.

## Testy

- Vitest: parser/serializer (tabela przypadków + roundtrip specyfikacji), usługi i komponenty z podstawionym `fetch`.
- Playwright (dymny): panel w stronie-hoście testowej z iframe, przekazanie tokenu, lista materiałów i zapis materiału
  na `docker compose`.
- .NET: CORS w Admin BFF (także zapytanie wstępne bez tokenu), `resolve` i treść plików w Admin BFF, nowe filtry i pola w
  materiałach, `q` w rejestrze.

## Do sprawdzenia na prawdziwym koncie Vimeo, przed ekranem wgrywania wideo

1. Czy przeglądarka może wysłać plik z originu panelu prosto na `uploadUrl` (CORS). Jeśli nie, wysyłka wideo wymaga innej drogi i
   osobnej decyzji.
2. Czy adres MP4 filmu prywatnego odtwarza się w `<video>` w panelu.

## Kolejność

1. Zmiany w API. 2. Szkielet panelu, token i lista materiałów. 3. Edytor materiału. 4. Media. 5. Kursy.

## Pozostawione wykonawcy

Układ plików w projekcie Angulara, wygląd zgodny z makietami (kolory i odstępy z makiet), teksty komunikatów po polsku.
