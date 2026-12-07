# Materiał i kurs po id zamiast sluga — projekt (mała zmiana)

Data: 2026-12-07. Decyzje użytkownika z rozmowy.

## Po co

Slug wpisuje redaktor; format jest pilnowany (`^[a-z0-9-]+$`, unikalny, niezmienny), ale jego treść nie — może być
dowolny. Aplikacja mobilna nie potrzebuje czytelnych adresów, więc materiał i kurs są wskazywane wyłącznie id.

## Decyzje

- Slug znika z modelu: `Content.Slug`, `Course.Slug`, value object `Slug`, błąd `slug_taken`, pole `slug` w żądaniach
  utworzenia i we wszystkich odpowiedziach, zdarzeniach (`ContentVersionPublished/Withdrawn`,
  `CourseVersionPublished/Withdrawn`) i dokumentach wyszukiwarki. Migracja usuwa kolumny i indeksy unikalne.
- Id na brzegu API to zwykły GUID (bez base62), jak dziś w `/v1/me/contents/{contentId:guid}/state`.
- Trasy czytelnika w serwisie i BFF-ach: `contents/{contentId:guid}`, `contents/{contentId:guid}/offline`,
  `courses/{courseId:guid}`; `contents/batch` przyjmuje listę id.
- Treść: link do materiału `content:<guid>` i `:::content` wskazują id materiału (GUID w zapisie z myślnikami, jak na
  brzegu API); sprawdzenie istnienia odwołania po id. `media:`, quizy i `:::embed` bez zmian (base62 ze spec).
- Kontrakty (`docs/contracts/*`), spec domeny i przykłady w niej, klienci Refitter w BFF-ach, testy — według powyższego.

## Podejścia

1. Id zamiast sluga wszędzie (wybrane przez użytkownika).
2. Slug generowany z tytułu przez serwis — odrzucone: dalej drugi identyfikator do utrzymania.
3. Bez zmian — odrzucone: slug dowolny.
4. Id w base62 — odrzucone przez użytkownika: GUID bez przekształceń.

## Zostawione budującemu

Nazwa migracji, kształt testów, kolejność commitów.
