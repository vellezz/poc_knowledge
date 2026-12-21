# Panel redakcyjny (mikrofrontend)

Edycja materiałów, kursów, mediów i słowników. Aplikacja główna pokazuje panel w `<iframe>` i przekazuje mu token użytkownika przez
`postMessage`; panel rozmawia tylko z Admin BFF. Angular 21 LTS i PrimeNG 21, jak w głównej aplikacji (sygnały, `resource`, `computed`; bez RxJS w kodzie panelu),
edytor na Tiptap/ProseMirror. Projekt: `docs/superpowers/specs/2026-12-07-editorial-microfrontend-design.md`.

## Osadzenie w aplikacji głównej

| Kierunek | Wiadomość | Kiedy |
|---|---|---|
| panel → aplikacja | `{ type: 'materials-editorial:ready' }` | panel się uruchomił i czeka na token |
| panel → aplikacja | `{ type: 'materials-editorial:token-expired' }` | Admin BFF odpowiedział 401; panel czeka na nowy token i ponawia żądanie |
| aplikacja → panel | `{ type: 'materials-editorial:token', token: '…' }` | odpowiedź na obie wiadomości; wolno też wysłać nowy token wcześniej |

```html
<iframe id="panel" title="Panel redakcyjny" src="https://panel.example" allow="fullscreen; clipboard-write"></iframe>
<script>
  const origin = 'https://panel.example';
  const frame = document.getElementById('panel');
  addEventListener('message', async event => {
    if (event.origin !== origin || event.source !== frame.contentWindow) return;
    if (!['materials-editorial:ready', 'materials-editorial:token-expired'].includes(event.data?.type)) return;
    frame.contentWindow.postMessage({ type: 'materials-editorial:token', token: await currentToken() }, origin);
  });
</script>
```

- Nasłuch trzeba założyć, zanim ramka dostanie adres. Po `token-expired` aplikacja musi oddać **nowy** token.
- Panel przyjmuje token tylko od okna nadrzędnego i tylko z domen z `hostOrigins`. Trzyma go wyłącznie w pamięci.
- Brak odpowiedzi przez 30 s panel pokazuje jako błąd logowania.
- Token musi mieć w `aud` Admin BFF i oba serwisy; panel czyta z niego zakresy (`scope`) i pokazuje tylko dozwolone akcje, a rozstrzygają serwisy.
- Pełny przykład: `host-demo/index.html`.

## Konfiguracja

Obraz (nginx) tworzy `config.json` przy starcie ze zmiennych środowiska, więc ten sam obraz działa wszędzie:

| Zmienna | Znaczenie |
|---|---|
| `ADMIN_BFF_URL` | publiczny adres Admin BFF |
| `HOST_ORIGINS` | domeny aplikacji głównych rozdzielone spacją; idą też do nagłówka CSP `frame-ancestors` |
| `DEV_TOKEN_URL` | tylko lokalnie: adres tokenu testowego, gdy panel otwarto poza ramką |

Admin BFF musi mieć domenę panelu w `Cors:AllowedOrigins`. Sonda: `/healthz`.

## Praca

Node 24 (`engines` w `package.json`).

```bash
npm ci
npm start                              # http://localhost:4200, ustawienia z public/config.json (Admin BFF na 18112)
npm test                               # Vitest
npm run build
npm run api                            # typy API z openapi/admin-bff.json
BROWSER_CHANNEL=chrome npm run smoke   # Playwright na stosie z docker compose; zakłada i usuwa własne dane
```

Bez `BROWSER_CHANNEL` smoke używa przeglądarki z `npx playwright install chromium`.

`openapi/admin-bff.json` odświeża test `OpenApiDocumentTests` z `tests/Bff/Admin.Bff.Tests` (ze zmienną `UPDATE_OPENAPI=1`); potem
`npm run api`.

## Układ

| Katalog | Co w nim jest |
|---|---|
| `src/app/core` | konfiguracja, token, klient API, błędy, stronicowanie, wspólne elementy ekranów |
| `src/app/editor` | edytor treści: odczyt `bodyJson`, zapis markdownu, węzły Tiptap, panel elementu |
| `src/app/materials`, `courses`, `media`, `dictionaries` | ekrany; wspólna część edytorów materiału i kursu to `core/version-screen.ts` |
| `src/app/compare` | porównanie dwóch wersji |

Treść edytor czyta z `bodyJson` (zna wszystkie elementy formatu) i zapisuje jako markdown. Gdy napotka element, którego nie
zna, odmawia edycji, żeby zapis niczego nie skasował. Nowy element formatu wymaga zmiany w `read-body.ts`, `write-markdown.ts` i
`nodes.ts`.
