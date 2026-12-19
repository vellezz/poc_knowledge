# Magazyny plików i Vimeo w serwisie mediów: projekt

Data: 2026-12-19. Stan: do zatwierdzenia. Rozszerza `2026-12-07-media-registry-design.md`.
Oznaczenie *(propozycja)* to moja decyzja do potwierdzenia, reszta pochodzi z rozmowy albo z istniejących zasad.

## Po co

Wdrożenia różnią się magazynem: raz jest S3, raz Azure Blob, raz DFS (udział CIFS/SMB zamontowany do poda jako dysk).
Wideo, którego rejestr dziś nie przyjmuje, ma obsłużyć Vimeo. Audio ma działać i z magazynu, i z Vimeo.

## Cele

- Magazyn plików to S3, Azure Blob albo DFS, używane zamiennie: jeden na wdrożenie, wybrany w konfiguracji.
- Redaktor wgrywa wideo, a czytelnik ogląda je w playerze aplikacji. Blok `:::video` daje się opublikować.
- Audio zawsze leży w magazynie (wariant A). Przy włączonej opcji serwis sam robi z niego MP4 i wysyła kopię do Vimeo
  (wariant C), bez udziału redaktora.
- Aplikacja nie rozróżnia magazynów: zawsze dostaje kod, adres i czas ważności.

## Poza zakresem

- Przenoszenie plików między magazynami i praca na kilku magazynach naraz.
- Panel Angulara (zatwierdzony, niewdrażany); tu powstaje tylko API dla niego.
- Beta plików MP3/WAV w Vimeo: brak osadzania, wybrane konta, brak opisu API.
- Miniatury wideo, rozdziały, statystyki Vimeo, player Vimeo w iframe.
- Tożsamość zarządzana Azure *(propozycja: na start connection string)*.

## Antycele

- Bajty plików przez BFF i serwis **z jednym wyjątkiem: DFS**. DFS nie jest wystawiony na zewnątrz, więc ruch idzie trasą
  aplikacja → BFF → media → DFS. Przy S3, Blob i Vimeo aplikacja nadal pobiera prosto od dostawcy.
- Serwis mediów wystawiony do internetu. Na zewnątrz są tylko BFF-y.
- Klucze i token Vimeo poza serwisem mediów.

## Podejścia

1. **Vimeo za osobnym interfejsem obok `IMediaStorage`**: wybrane. Vimeo samo nadaje identyfikator, wymaga rozmiaru przed
   wgraniem i przetwarza plik w tle, więc ma inny cykl życia niż magazyn.
2. Vimeo jako czwarta implementacja `IMediaStorage`: odrzucone, bo `UploadAsync(klucz, strumień)` nie odda
   identyfikatora, stanu ani rozmiaru, a wyjątki rozeszłyby się po przypadkach użycia.

Audio: A (magazyn) i C (konwersja przez ffmpeg) wybrane razem; B (redaktor sam przygotowuje MP4) odrzucone.

## Magazyn plików

`IMediaStorage` zostaje bez zmian. `Storage:Provider` (`S3`, `AzureBlob`, `Dfs`) wybiera implementację, a ustawienia
każdej mają własną podsekcję. Walidowana przy starcie jest tylko sekcja wybranego magazynu. Dzisiejsze klucze
`Storage:*` przechodzą do `Storage:S3:*`.

| | S3 | AzureBlob | DFS |
|---|---|---|---|
| Ustawienia | jak dziś | `ConnectionString`, `Container`, opcjonalny `PublicEndpoint` | `RootPath`, `UrlSigningKey` |
| Zapis | wieloczęściowy, 8 MB w pamięci | blokami, 8 MB w pamięci | do pliku tymczasowego obok, potem zmiana nazwy |
| Adres | podpisany S3 | SAS do odczytu | podpisana ścieżka względna (niżej) |
| Gotowość `/healthz` | lista obiektów | odczyt właściwości kontenera | katalog istnieje i daje się wylistować |

Kontener i udział zakłada wdrożenie, nigdy serwis. Usunięcie nieistniejącego obiektu nie jest błędem w żadnym z nich.

### Odczyt z DFS przez BFF

1. `resolve` zwraca ścieżkę `/v1/media/content/{klucz}?purpose=&expires=&signature=`. Podpis to HMAC-SHA256 klucza obiektu,
   celu i czasu wygaśnięcia, liczony z `UrlSigningKey` wspólnego dla wszystkich podów.
2. BFF czytelnika (Mental, Fizjo) zamienia adres względny na bezwzględny ze swoim `PublicBaseUrl`. Adres bezwzględny (S3,
   Blob, Vimeo) przekazuje bez zmian.
3. BFF ma trasę `GET` i `HEAD /v1/media/content/{klucz}`, która strumieniowo przekazuje żądanie do serwisu mediów razem z
   `Range` i `If-Range`, a z powrotem status (200, 206, 304, 416), długość, zakres i typ. Niczego nie buforuje. Używa osobnego klienta
   bez całkowitego limitu czasu, jak dzisiejsze wgrywanie w Admin BFF.
4. Serwis mediów sprawdza podpis i czas, po czym wydaje plik wbudowanym mechanizmem ASP.NET Core z obsługą zakresów, więc
   przewijanie i wznawianie działa. Zły podpis albo czas → 403. Przy innym magazynie niż DFS trasa odpowiada 404.

Trasa nie wymaga tokenu użytkownika, bo odtwarzacze nie dodają nagłówków; uprawnieniem jest podpis, tak samo jak w S3 i
SAS. Ważność jak dziś: 15 min dla obrazów i załączników, 4 h dla audio i pobierania. Klucz obiektu pochodzi z
podpisanego adresu, a ścieżka na dysku po złożeniu musi leżeć w `RootPath`.

Skutek do zaakceptowania: odtwarzanie audio z DFS zajmuje połączenie w BFF i w serwisie mediów, a wdrożenie BFF-a je przerywa.

## Vimeo

Port `IVideoPlatform` z adapterem na `HttpClient` i standardową odpornością: utwórz film, pobierz stan, pobierz adresy,
wyślij plik, usuń. Ustawienia: `Vimeo:AccessToken`, `Vimeo:Audio` (domyślnie `false`). Bez tokenu Vimeo jest wyłączone:
próba dodania wideo daje 422 `video_not_supported`. Filmy są prywatne (`privacy.view: nobody`, `privacy.embed: private`).

Wymagania konta: plan Standard lub wyższy i zakresy tokenu `public`, `private`, `upload`, `edit`, `delete`, `video_files`.

### Stan pliku

Plik dostaje opcjonalne dane Vimeo: identyfikator i stan `pending` (audio czeka na konwersję), `uploading`,
`processing`, `ready`, `failed`. Wideo nie ma obiektu w magazynie, więc klucz magazynu staje się opcjonalny.
API pokazuje `status`: `ready` dla pliku, który da się wydać czytelnikowi, inaczej stan Vimeo. Audio jest `ready` od razu,
bo ma oryginał w magazynie. Dochodzi migracja EF, stosowana ręcznie.

### Wideo

1. Panel: `POST /v1/media/videos` z `{ fileName, contentType, sizeBytes }` przez Admin BFF → 201 z kodem i `uploadUrl`.
2. Panel wysyła plik protokołem tus prosto do Vimeo. Plik nie przechodzi przez BFF ani serwis.
3. Worker sprawdza stan w Vimeo i ustawia `processing`, potem `ready` albo `failed`. Wgranie niedokończone przez 24 h
   usuwa *(propozycja)*.

Typy `video/mp4`, `video/quicktime`, `video/webm`, limit 5 GB *(propozycja)*. Napisy WebVTT są dozwolone także dla wideo,
leżą w magazynie plików i wracają w `subtitlesUrl`, bo film gra player aplikacji, a nie Vimeo.

### Audio (wariant C)

Przy `Vimeo:Audio: true` nowe audio dostaje stan `pending`. Worker:

1. czyta oryginał z magazynu i przez ffmpeg robi MP4 z czarnym obrazem i dźwiękiem AAC;
2. zapisuje wynik w magazynie jako obiekt tymczasowy, bo kontener nie ma miejsca na pliki, a Vimeo wymaga rozmiaru z góry;
3. wysyła go do Vimeo, usuwa obiekt tymczasowy i czeka na `ready`.

Oryginał zostaje na stałe. Dzięki temu audio gra od razu po wgraniu, a awaria konwersji albo Vimeo niczego nie blokuje.
Wyłączenie opcji wraca do odtwarzania z magazynu. Pliki wgrane przed włączeniem opcji nie są konwertowane *(propozycja)*.

### Co dostaje czytelnik (`resolve`)

| Plik | `view` | `download` (offline) |
|---|---|---|
| obraz, załącznik | magazyn | magazyn |
| audio | HLS z Vimeo, gdy `ready` i opcja włączona; inaczej magazyn | zawsze magazyn (oryginał) |
| wideo | HLS z Vimeo | MP4 z Vimeo, najwyżej 720p *(propozycja)* |

- `contentType` i `sizeBytes` opisują to, co jest pod `url`. Dla HLS typ to `application/vnd.apple.mpegurl`, a rozmiar jest
  `null`, więc `sizeBytes` w odpowiedzi `resolve` staje się opcjonalne. Nowych pól nie ma.
- `expiresAt` dla Vimeo pochodzi z odpowiedzi Vimeo, a nie z naszych 15 min i 4 h.
- Adresy Vimeo są trzymane w pamięci poda do połowy pozostałego czasu ważności. Limit Vimeo to 250 zapytań na minutę w
  planie Standard na cały serwis.
- Wideo, którego nie da się wydać (nie `ready`, Vimeo nie odpowiada), trafia do `missing`; reszta ekranu działa. Audio
  wraca wtedy do magazynu.

### Publikacja i usuwanie

- `lookup` zwraca `status` znalezionych plików. Admin BFF odmawia publikacji z plikiem innym niż `ready`: 409
  `media_not_ready` z listą kodów. Brak pliku to nadal `missing_media`.
- Usunięcie pliku usuwa też film w Vimeo. Kolejność jak dziś: najpierw wiersz w bazie.

## Media.Worker

Nowy host `src/Services/Media/Media.Worker`, jak `Materials.Worker`, z ffmpeg w obrazie. Konwersja nie obciąża wtedy API, a
ffmpeg nie trafia do jego obrazu (chiseled). Worker bierze zadania z bazy: warunkowym `UPDATE` ustawia czas następnej
próby, więc dwa pody nie wezmą tego samego pliku. Próby rzadsze po błędzie, po pięciu stan `failed` *(propozycja)*. Bez kolejki, bo
serwis mediów nie używa RabbitMQ. Worker działa tylko przy skonfigurowanym Vimeo.

## Testy

- Te same testy kontraktu `IMediaStorage` dla S3 (SeaweedFS), Blob (Azurite) i DFS (katalog tymczasowy).
- DFS przez BFF: cały plik, zakres, zły podpis, wygasły adres, próba wyjścia poza `RootPath`.
- Vimeo: adapter na atrapie HTTP; przypadki użycia na atrapie portu; przejęcie zadania przez dwa workery.
- Konwersja: prawdziwy ffmpeg w kontenerze, MP3, M4A i WAV.
- Zmiany kontraktu w `docs/contracts/bff-media.md`, spec, OpenAPI, klientach BFF, README i `docker-compose.yml`.

## Do sprawdzenia na prawdziwym koncie Vimeo

Testy na atrapie tego nie wykażą; potrzebny jest token konta Standard:

1. Czas ważności adresów HLS i MP4 (dokumentacja go nie podaje) i czy starcza na długi film.
2. Czy Vimeo przyjmuje MP4 strumieniowy z ffmpeg i film z nieruchomym obrazem.
3. Czy przeglądarka może wysyłać plik prosto na `uploadUrl` z domeny panelu (CORS).

## Zostawione budującemu

Nazwy klas i kolumn według konwencji repozytorium, parametry ffmpeg, odstępy odpytywania, podział na pliki.
