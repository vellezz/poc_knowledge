# Znane naruszenia reguł architektury

Wygenerowane przez uruchomienie reguł z `ArchitectureTests` (stan po R2b). Lista ma zejść do zera w zadaniu, które włącza regułę;
wtedy test traci `Skip`, a sekcja znika z tego pliku. Regeneracja: ustawić `MATERIALS_ARCH_REPORT` na istniejący katalog
i uruchomić testy klasy `Materials.Tests.Architecture.ArchitectureTests` (pominięte reguły też się wtedy wykonają, a lista
naruszeń każdej reguły trafi do `<reguła>.txt`). Format: typ naruszający -> typy, od których nie wolno mu zależeć.

Reguły włączone w R1 (bez naruszeń): Catalog ↔ Activity, czystość Markup, Contracts bez referencji projektów,
czystość domeny obu kontekstów, API obu kontekstów zależne tylko od aplikacji. Włączona w R2a (bez naruszeń): handlery komend
katalogu bez EF Core, klienta SQL, infrastruktury i API kontekstu. Włączone w R2b (bez naruszeń): aplikacja katalogu bez
infrastruktury i API kontekstu oraz bez EF Core i klienta SQL (zapytania mają handlery w `Catalog.Infrastructure.Queries`),
`Materials.Shared.*` bez zależności od kontekstów i `ContextMap`.

## Activity_application_does_not_depend_on_infrastructure_or_api — enabled in R3 (14)

- `Materials.Activity.Application.ActivityModule -> Materials.Activity.Infrastructure.Persistence.ActivityDbContext`
- `Materials.Activity.Application.Completion.CompletionEvaluator -> Materials.Activity.Infrastructure.Persistence.ActivityDbContext`
- `Materials.Activity.Application.Completion.QuizCompletedHandler -> Materials.Activity.Infrastructure.Persistence.ActivityDbContext`
- `Materials.Activity.Application.Courses.EnrollmentService -> Materials.Activity.Infrastructure.Persistence.ActivityDbContext`
- `Materials.Activity.Application.Ingest.Appliers.ChecklistItemApplier -> Materials.Activity.Infrastructure.Persistence.ActivityDbContext`
- `Materials.Activity.Application.Ingest.Appliers.ContentOpenedApplier -> Materials.Activity.Infrastructure.Persistence.ActivityDbContext`
- `Materials.Activity.Application.Ingest.Appliers.FavoriteAddedApplier -> Materials.Activity.Infrastructure.Persistence.ActivityDbContext`
- `Materials.Activity.Application.Ingest.Appliers.FavoriteRemovedApplier -> Materials.Activity.Infrastructure.Persistence.ActivityDbContext`
- `Materials.Activity.Application.Ingest.Appliers.ProgressApplier -> Materials.Activity.Infrastructure.Persistence.ActivityDbContext`
- `Materials.Activity.Application.Ingest.Appliers.RatingApplier -> Materials.Activity.Infrastructure.Persistence.ActivityDbContext`
- `Materials.Activity.Application.Ingest.ClientEventProcessor -> Materials.Activity.Infrastructure.Persistence.ActivityDbContext`
- `Materials.Activity.Application.Ingest.ContentStateWriter -> Materials.Activity.Infrastructure.Persistence.ActivityDbContext`
- `Materials.Activity.Application.Privacy.UserDataEraser -> Materials.Activity.Infrastructure.Persistence.ActivityDbContext`
- `Materials.Activity.Application.Reading.ActivityReadService -> Materials.Activity.Infrastructure.Persistence.ActivityDbContext`
