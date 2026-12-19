# Panel redakcyjny (mikrofrontend Angular) Implementation Plan

**Goal:** Panel Angulara w iframe do edycji materiałów, kursów i mediów, z tokenem przekazywanym przez `postMessage`, razem ze zmianami w API, których potrzebuje.

**Architecture:** `src/Web/materials-editorial` rozmawia wyłącznie z Admin BFF (typy z OpenAPI, natywny `fetch`). Najpierw brakujące trasy i pola w materiałach, rejestrze i BFF-ie, potem panel.

**Tech Stack:** .NET 10; Angular 22 (standalone, zoneless, sygnały, `resource`), Tiptap 3, openapi-typescript + openapi-fetch, tus-js-client, Vitest, Playwright, nginx-unprivileged.

**Spec:** `docs/superpowers/specs/2026-12-07-editorial-microfrontend-design.md`

## Global Constraints

- Bez RxJS w kodzie panelu; `effect` tylko do świata poza Angularem (Tiptap, `postMessage`, tytuł strony).
- Token tylko w pamięci; wiadomości tylko od `window.parent` i originów z `config.json`; `targetOrigin` nigdy `*`.
- Kontrolery z blokami `{ }`; każdy BFF samodzielny; kontrakty (`docs/contracts`), dokumenty OpenAPI i klienci odświeżeni razem ze zmianą.
- Teksty panelu po polsku; kolory i odstępy z makiet.

## Review Focus

- Markdown, którego edytor nie rozumie, nie może zostać po cichu zgubiony: blokada edycji z komunikatem.
- 401 w trakcie zapisu: ponowienie po nowym tokenie, bez utraty treści.
- 409 `concurrency_conflict`: treść redaktora zostaje na ekranie.
- Wiadomość z tokenem z obcego originu jest ignorowana.
- Wyjście z niezapisanym szkicem pyta o potwierdzenie.

## Zadania

1. **API materiałów** – `GET /v1/editorial/contents`: filtry `type`, `experience`, w wersji `experiences`, `reviewDueAt`, `isStale`;
   `LessonDto`: `type`, `versions`; `WhereUsedItem`: `title`. Testy integracyjne list, kursu i „gdzie użyto”.
2. **Rejestr mediów** – `GET /v1/media?q=`. Testy HTTP.
3. **Admin BFF** – `Cors:AllowedOrigins`, `POST /v1/media/resolve`, `GET|HEAD /v1/media/content/{**key}`, `PublicBaseUrl`, `media.access` w `DevToken`,
   nowe parametry list. Testy BFF-a. Kontrakty, README.
4. **Szkielet panelu** – projekt, `config.json`, most `postMessage`, klient API z ponowieniem po 401, router hash, powłoka.
   Testy: most (obcy origin, brak `parent`), ponowienie po 401.
5. **Format treści** – `parseMarkdown(text): DocNode` i `serializeMarkdown(doc): string`, czyste funkcje; test roundtrip przykładu ze
   specyfikacji i tabela przypadków; nieznana składnia → `MarkdownError` z linią.
6. **Edytor** – węzły Tiptap dla 21 bloków, pasek, panel „Element”, wybór pliku i materiału.
7. **Ekrany** – lista i edytor materiału, media, lista i edytor kursu. Testy komponentów z podstawionym `fetch`.
8. **Uruchomienie** – obraz nginx (`frame-ancestors`), compose, strona-host do prób, test dymny Playwright na compose, README.
