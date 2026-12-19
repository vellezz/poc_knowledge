# Magazyny plików i Vimeo w serwisie mediów: projekt

Data: 2026-12-19. Stan: zatwierdzony. Rozszerza `2026-12-07-media-registry-design.md`.
Oznaczenie *(propozycja)* to moja decyzja do potwierdzenia, reszta pochodzi z rozmowy albo z istniejących zasad.

## Po co

Wdrożenia różnią się magazynem: raz jest S3, raz Azure Blob, raz DFS (udział CIFS/SMB zamontowany do poda jako dysk).
Wideo, którego rejestr dziś nie przyjmuje, ma obsłużyć Vimeo. Audio trafia do magazynu albo do Vimeo, zależnie od
ustawienia wdrożenia.

## Cele

- Magazyn plików to S3, Azure Blob albo DFS, używane zamiennie: jeden na wdrożenie, wybrany w konfiguracji.
- Redaktor wgrywa wideo, a czytelnik ogląda je w playerze aplikacji. Blok `:::video` daje się opublikować.
- Audio działa w jednym z dwóch trybów, wybranym w konfiguracji: A (`Storage`), plik leży w magazynie, albo C (`Vimeo`),
  serwis sam robi z niego MP4 i audio żyje w Vimeo, jak wideo. Tryby się nie łączą.
- Pliki w magazynie są pogrupowane per materiał albo kurs i mają czytelne nazwy.
- Parametry nowych funkcji są w appsettings, bo plan konta Vimeo nie jest jeszcze znany.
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

Audio: A (magazyn) i C (konwersja przez ffmpeg) wybrane jako zamienne tryby; B (redaktor sam przygotowuje MP4) odrzucone.

## Magazyn plików

`IMediaStorage` zachowuje dzisiejsze metody i dostaje odczyt dla workera (strumień i wejście dla ffmpeg).
`Storage:Provider` (`S3`, `AzureBlob`, `Dfs`) wybiera implementację, a ustawienia
każdej mają własną podsekcję. Walidowana przy starcie jest tylko sekcja wybranego magazynu. Dzisiejsze klucze
`Storage:*` przechodzą do `Storage:S3:*`.

| | S3 | AzureBlob | DFS |
|---|---|---|---|
| Ustawienia | jak dziś | `ConnectionString`, `Container`, opcjonalny `PublicEndpoint` | `RootPath`, `UrlSigningKey` |
| Zapis | wieloczęściowy, 8 MB w pamięci | blokami, 8 MB w pamięci | do pliku tymczasowego obok, potem zmiana nazwy |
| Adres | podpisany S3 | SAS do odczytu | podpisana ścieżka względna (niżej) |
| Gotowość `/healthz` | lista obiektów | odczyt właściwości kontenera | katalog istnieje i daje się wylistować |

Kontener i udział zakłada wdrożenie, nigdy serwis. Usunięcie nieistniejącego obiektu nie jest błędem w żadnym z nich.

### Katalogi i nazwy plików

Ten sam układ obowiązuje w S3, Blob i na DFS:

```
materials/{contentId}/oddech-4-7-8-2oWtZKk4FOd1qicROYSEI3.png
materials/{contentId}/relaksacja-57E8Ajp3mbYxokJpIaVtv0.mp3
materials/{contentId}/relaksacja-57E8Ajp3mbYxokJpIaVtv0.pl.vtt
courses/{courseId}/okladka-….webp
shared/2026/12/jan-kowalski-….jpg
```

- Katalog nazywa się identyfikatorem, a nie tytułem, bo tytuł się zmienia i bywa inny w każdym języku.
- Nazwa to oryginalna nazwa pliku bez polskich znaków, spacji i znaków specjalnych, małymi literami, skrócona do 60 znaków, plus kod
  pliku i rozszerzenie wynikające z typu. Kod daje unikalność, gdy dwa pliki nazywają się tak samo. Gdy z nazwy nic nie zostaje,
  jest nią rodzaj pliku (`image`, `audio`, `attachment`).
- Wgranie przyjmuje opcjonalny parametr `contentId` albo `courseId` (GUID; oba naraz → 422). Dotyczy to `POST /v1/media` i
  `POST /v1/media/videos`. Admin BFF przekazuje go dalej, a rejestr nie sprawdza, czy taki materiał istnieje, bo serwisy się
  nie wołają. Wgranie bez wskazania, np. zdjęcie osoby, trafia do `shared/{rok}/{miesiąc}`.
- Katalog mówi, gdzie plik wgrano, a nie gdzie go użyto. Plik użyty w drugim materiale zostaje na miejscu i nadal działa po kodzie;
  użycia pokazuje „gdzie użyto”.
- Napisy i obiekty tymczasowe konwersji leżą obok swojego pliku; napisy wideo w katalogu jego materiału. Film w Vimeo dostaje
  tytuł z oryginalnej nazwy pliku.
- Klucz jest zapisany przy pliku, więc pliki wgrane wcześniej zostają w `files/` i działają bez przenoszenia. Kolumny kluczy
  są wydłużane osobną migracją.

### Odczyt z DFS przez BFF

1. `resolve` zwraca ścieżkę `v1/media/content/{klucz}?purpose=&expires=&signature=`. Podpis to HMAC-SHA256 klucza obiektu,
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
wyślij plik, usuń. Bez `Vimeo:AccessToken` Vimeo jest wyłączone: próba dodania wideo daje 422 `video_not_supported`, a
`Audio:Provider: Vimeo` zatrzymuje start serwisu z czytelnym błędem. Filmy są prywatne (`privacy.view: nobody`, `privacy.embed: private`).

Wymagania konta: plan Standard lub wyższy (konto ma wyższy plan, nazwa do ustalenia) i zakresy tokenu `public`, `private`, `upload`, `edit`, `delete`, `video_files`.

### Stan pliku

Plik dostaje opcjonalne dane Vimeo: identyfikator i stan `pending` (audio czeka na konwersję), `uploading`,
`processing`, `ready`, `failed`. Wideo nie ma obiektu w magazynie, ale zachowuje klucz, bo
wyznacza on katalog i nazwę napisów.
API pokazuje `status`: `ready` dla pliku, który da się wydać czytelnikowi, inaczej stan Vimeo. Plik z magazynu (także audio
w trybie A) jest `ready` od razu. Dochodzi migracja EF, stosowana ręcznie.

### Wideo

1. Panel: `POST /v1/media/videos` z `{ fileName, contentType, sizeBytes }` przez Admin BFF → 201 z kodem i `uploadUrl`.
2. Panel wysyła plik protokołem tus prosto do Vimeo. Plik nie przechodzi przez BFF ani serwis.
3. Worker sprawdza stan w Vimeo i ustawia `processing`, potem `ready` albo `failed`. Wgranie niedokończone przez
   `Vimeo:AbandonedUploadAfter` usuwa.

Typy `video/mp4`, `video/quicktime`, `video/webm`, limit `Vimeo:MaxVideoBytes`. Napisy WebVTT są dozwolone także dla wideo,
leżą w magazynie plików i wracają w `subtitlesUrl`, bo film gra player aplikacji, a nie Vimeo.

### Audio

Redaktor w obu trybach wgrywa ten sam plik tą samą trasą (`POST /v1/media`). O reszcie decyduje `Audio:Provider`:

- **`Storage` (A):** działa jak dziś. Vimeo nie jest potrzebne.
- **`Vimeo` (C):** wgrany plik ląduje w magazynie tylko na czas konwersji i dostaje stan `pending`. Worker:
  1. przez ffmpeg robi z niego MP4 z czarnym obrazem i dźwiękiem AAC;
  2. zapisuje wynik w magazynie jako obiekt tymczasowy, bo kontener nie ma miejsca na pliki, a Vimeo wymaga rozmiaru z góry;
  3. wysyła go do Vimeo, usuwa obiekt tymczasowy i czeka na `ready`;
  4. po `ready` usuwa z magazynu także wgrany plik *(propozycja: audio zostaje wtedy tylko w Vimeo, tak jak wideo)*.

Do `ready` audio w trybie C nie da się odtworzyć ani opublikować. Po `failed` wgrany plik zostaje w magazynie, żeby dało się
znaleźć przyczynę; redaktor usuwa pozycję i wgrywa ją ponownie. Napisy w obu trybach leżą w magazynie.

Zmiana ustawienia dotyczy nowych plików. Wcześniejsze są wydawane stamtąd, gdzie leżą, bo zapisuje to wiersz pliku. Po
przejściu na `Storage` token Vimeo musi więc zostać, dopóki są tam pliki.

### Co dostaje czytelnik (`resolve`)

| Plik | `view` | `download` (offline) |
|---|---|---|
| obraz, załącznik | magazyn | magazyn |
| audio w magazynie (A) | magazyn | magazyn |
| audio w Vimeo (C) | HLS z Vimeo | MP4 z Vimeo, najmniejszy |
| wideo | HLS z Vimeo | MP4 z Vimeo, najwyżej `Vimeo:DownloadMaxHeight` |

- `contentType` i `sizeBytes` opisują to, co jest pod `url`. Dla HLS typ to `application/vnd.apple.mpegurl`, a rozmiar jest
  `null`, więc `sizeBytes` w odpowiedzi `resolve` staje się opcjonalne. Nowych pól nie ma.
- `expiresAt` dla Vimeo pochodzi z odpowiedzi Vimeo, a nie z naszych 15 min i 4 h.
- Adresy Vimeo są trzymane w pamięci poda przez część ich czasu ważności (`Vimeo:LinkCacheFraction`), bo Vimeo liczy
  limit zapytań na minutę dla całego serwisu. Limit zależy od planu: Standard 250, Advanced 750, Studio 1500, Enterprise
  2500. Serwis nie musi znać planu: po odpowiedzi 429 czeka do czasu podanego przez Vimeo.
- Wideo i audio z Vimeo, których nie da się wydać (nie `ready`, Vimeo nie odpowiada), trafiają do `missing`; reszta ekranu działa.

### Publikacja i usuwanie

- `lookup` zwraca `status` znalezionych plików. Admin BFF odmawia publikacji z plikiem innym niż `ready`: 409
  `media_not_ready` z listą kodów. Brak pliku to nadal `missing_media`.
- Usunięcie pliku usuwa też film w Vimeo i obiekty tymczasowe. Kolejność jak dziś: najpierw wiersz w bazie.

## Media.Worker

Nowy host `src/Services/Media/Media.Worker`, jak `Materials.Worker`, z ffmpeg w obrazie. Konwersja nie obciąża wtedy API, a
ffmpeg nie trafia do jego obrazu (chiseled). Worker bierze zadania z bazy: warunkowym `UPDATE` ustawia czas następnej
próby, więc dwa pody nie wezmą tego samego pliku. Po nieudanej konwersji próby są coraz rzadsze, a po
`Worker:MaxAttempts` plik dostaje stan `failed`. Sama niedostępność Vimeo tylko przesuwa termin. Bez kolejki, bo
serwis mediów nie używa RabbitMQ. Worker działa tylko przy skonfigurowanym Vimeo.

## Konfiguracja

Wartości domyślne *(propozycja)* są w `appsettings.json`, walidowane przy starcie; wdrożenie nadpisuje je zmiennymi
środowiskowymi. Sekrety (klucze, token, connection string) nie trafiają do repozytorium.

```json
{
  "Storage": {
    "Provider": "S3",
    "S3": { "ServiceUrl": "http://localhost:8333", "PublicEndpoint": null, "Bucket": "media" },
    "AzureBlob": { "Container": "media", "PublicEndpoint": null },
    "Dfs": { "RootPath": "/mnt/media" }
  },
  "Audio": { "Provider": "Storage" },
  "Vimeo": {
    "BaseAddress": "https://api.vimeo.com",
    "PrivacyView": "nobody",
    "PrivacyEmbed": "private",
    "MaxVideoBytes": 5368709120,
    "DownloadMaxHeight": 720,
    "LinkCacheFraction": 0.5,
    "AbandonedUploadAfter": "1.00:00:00"
  },
  "Worker": {
    "PollInterval": "00:00:10",
    "StatusCheckInterval": "00:00:30",
    "RetryDelay": "00:01:00",
    "MaxAttempts": 5,
    "ConversionTimeout": "00:30:00"
  },
  "Ffmpeg": { "Path": "ffmpeg", "VideoSize": "640x360", "FrameRate": 1, "AudioBitrate": "192k" }
}
```

API i worker czytają te same sekcje `Storage`, `Audio` i `Vimeo`; `Worker` i `Ffmpeg` ma tylko worker. BFF-y czytelnika
dostają `PublicBaseUrl`. Stałymi w kodzie zostają dzisiejsze limity obrazów, audio, załączników i tekstów oraz ważność
adresów magazynu.

## Testy

- Te same testy kontraktu `IMediaStorage` dla S3 (SeaweedFS), Blob (Azurite) i DFS (katalog tymczasowy).
- DFS przez BFF: cały plik, zakres, zły podpis, wygasły adres, próba wyjścia poza `RootPath`.
- Vimeo: adapter na atrapie HTTP; przypadki użycia na atrapie portu; przejęcie zadania przez dwa workery.
- Audio w obu trybach i po zmianie trybu: stare pliki nadal się odtwarzają.
- Konwersja: prawdziwy ffmpeg w kontenerze, MP3, M4A i WAV.
- Zmiany kontraktu w `docs/contracts/bff-media.md`, spec, OpenAPI, klientach BFF, README i `docker-compose.yml`.

## Do sprawdzenia na prawdziwym koncie Vimeo

Testy na atrapie tego nie wykażą; potrzebny jest token konta:

1. Czas ważności adresów HLS i MP4 (dokumentacja go nie podaje) i czy starcza na długi film.
2. Czy Vimeo przyjmuje MP4 strumieniowy z ffmpeg i film z nieruchomym obrazem.
3. Czy przeglądarka może wysyłać plik prosto na `uploadUrl` z domeny panelu (CORS).

## Zostawione budującemu

Nazwy klas i kolumn według konwencji repozytorium, parametry ffmpeg, odstępy odpytywania, podział na pliki.
