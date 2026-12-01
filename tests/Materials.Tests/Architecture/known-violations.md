# Znane naruszenia reguł architektury

Wygenerowane przez uruchomienie reguł z `ArchitectureTests` (stan po R3). Lista ma zejść do zera w zadaniu, które włącza regułę;
wtedy test traci `Skip`, a sekcja znika z tego pliku. Regeneracja: ustawić `MATERIALS_ARCH_REPORT` na istniejący katalog
i uruchomić testy klasy `Materials.Tests.Architecture.ArchitectureTests` (pominięte reguły też się wtedy wykonają, a lista
naruszeń każdej reguły trafi do `<reguła>.txt`). Format: typ naruszający -> typy, od których nie wolno mu zależeć.

Reguły włączone w R1 (bez naruszeń): Catalog ↔ Activity, czystość Markup, Contracts bez referencji projektów,
czystość domeny obu kontekstów, API obu kontekstów zależne tylko od aplikacji. Włączona w R2a (bez naruszeń): handlery komend
katalogu bez EF Core, klienta SQL, infrastruktury i API kontekstu. Włączone w R2b (bez naruszeń): aplikacja katalogu bez
infrastruktury i API kontekstu oraz bez EF Core i klienta SQL (zapytania mają handlery w `Catalog.Infrastructure.Queries`),
`Materials.Shared.*` bez zależności od kontekstów i `ContextMap`. Włączone w R3 (bez naruszeń): aplikacja Aktywności bez
infrastruktury i API kontekstu oraz bez EF Core i klienta SQL (jedyny wyłączony typ: `Activity.Application.Privacy.UserDataEraser`,
usuwany w następnym zadaniu), `ContextMap` bez infrastruktury kontekstów i bez EF Core / klienta SQL.

Żadna reguła nie jest pominięta; brak znanych naruszeń.
