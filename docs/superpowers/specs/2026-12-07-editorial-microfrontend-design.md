# Mikrofrontend panelu redakcyjnego (Angular): materiały, kursy, media

## Cel

Redaktor edytuje materiały, kursy i pliki mediów w panelu osadzonym w innej aplikacji (host). Panel rozmawia wyłącznie z
Admin BFF. Ekrany według makiet „Makiety aplikacji – mental i fizjo” (plansze `Panel`, `PanelEdytor`, `PanelKurs`,
`PanelMedia`).

- W zakresie: lista materiałów, edytor materiału (WYSIWYG z bocznym panelem: element, materiał, ukończenie, co dalej),
  lista i edytor kursu (moduły, lekcje, gotowość języków, treść kursu), media (lista, wgrywanie, teksty per język,
  napisy, gdzie użyto, usuwanie).
- Poza zakresem (decyzja użytkownika): recenzja i porównanie wersji, tłumaczenie blok po bloku, słowniki. Przejścia
  obiegu (wyślij do recenzji, opublikuj kurs) są dostępne jako przyciski akcji.
- Antycele: logowanie w panelu, własny magazyn stanu, RxJS w kodzie panelu.

## Decyzje użytkownika

- Osadzenie: **iframe**. Host wstawia `<iframe>` z adresem panelu i przekazuje token przez `postMessage`.
- Edytor: **Tiptap (ProseMirror)** z własnymi węzłami bloków i własnym parserem/serializerem rozszerzonego markdownu.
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
- Admin BFF: CORS dla originów panelu z konfiguracji `Cors:AllowedOrigins` (pusta lista = brak CORS); nic więcej się
  nie zmienia.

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
  elementy składni”). Parser i serializer własne, czyste funkcje TypeScript, testowane tabelą przypadków i testem
  „markdown → dokument → markdown” na przykładzie ze specyfikacji (bez strat, z zachowaniem `{#id}`).
- Węzły: nagłówki 2–5, akapit, listy (2 poziomy), cytat, linia, obraz `media:`, tabela do 3 kolumn oraz 15 bloków
  specjalnych (`callout`, `quote`, `steps`, `takeaways`, `checklist`, `expandable`, `faq`, `gallery`, `video`, `audio`,
  `stat`, `attachment`, `content`, `link`, `embed`). Znaczniki w tekście: pogrubienie, kursywa, link (`https:`,
  `content:`, `cite:`, `term:`).
- Walidacja ostateczna zostaje na serwerze; błędy zapisu (`validation_failed` z `errors[]`) pokazywane przy przycisku
  zapisu i, gdy wskazują blok po id, przy bloku.
- Kurs używa tego samego edytora bez `checklist` i `cite:`.
- Zapis: przycisk „Zapisz” (PUT wersji z `rowVersion`); konflikt 409 → komunikat z opcją przeładowania. Bez autozapisu
  w tym etapie.
- Media w treści: wybór pliku z rejestru (okno z listą mediów i wgrywaniem), kod wstawiany do węzła.

## Ekrany

- **Materiały**: lista z wyszukiwaniem, filtrem stanu i języka (filtry API: `q`, `state`, `language`), stan wersji per
  język, „Nowy materiał” (wybór typu → utworzenie → edytor).
- **Edytor materiału**: tytuł, przełącznik języka (wersje materiału; „dodaj język” tworzy wersję), stan i numer wersji,
  zapis, akcje obiegu dozwolone w stanie (np. wyślij do recenzji), nowa wersja z opublikowanej. Boczny panel: Element
  (ustawienia zaznaczonego bloku), Materiał (experience, tagi, poziom, autorzy i recenzent, źródła, offline, termin
  przeglądu), Ukończenie (próg czytania, wymagane quizy), Co dalej (lista pozycji).
- **Kursy**: lista; edytor kursu: moduły i lekcje (dodaj z listy materiałów, przesuń, usuń), gotowość języków
  (wyliczana ze stanów wersji lekcji), publikacja przez przejście obiegu, ustawienia i treść kursu w edytorze.
- **Media**: lista z filtrem rodzaju, wgrywanie (strumieniowo przez `FormData`), teksty per język (alt, podpis,
  transkrypcja), napisy dla audio, „gdzie użyto”, usuwanie (blokada 409 `media_in_use` pokazana z listą użyć).

## Testy

- Vitest: parser/serializer (tabela przypadków + roundtrip specyfikacji), usługi i komponenty z podstawionym `fetch`.
- Playwright (dymny): panel w stronie-hoście testowej z iframe, przekazanie tokenu, lista materiałów i zapis materiału
  na `docker compose`.
- .NET: test CORS w Admin BFF.

## Pozostawione wykonawcy

Układ plików w projekcie Angulara, wygląd zgodny z makietami (kolory i odstępy z makiet), teksty komunikatów po polsku.
