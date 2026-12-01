# Znane naruszenia reguł architektury

Wygenerowane przez uruchomienie reguł z `ArchitectureTests` (stan po R1). Lista ma zejść do zera w zadaniu, które włącza regułę;
wtedy test traci `Skip`, a sekcja znika z tego pliku. Regeneracja: ustawić `MATERIALS_ARCH_REPORT` na istniejący katalog
i uruchomić testy klasy `Materials.Tests.Architecture.ArchitectureTests` (pominięte reguły też się wtedy wykonają, a lista
naruszeń każdej reguły trafi do `<reguła>.txt`). Format: typ naruszający -> typy, od których nie wolno mu zależeć.

Reguły włączone w R1 (bez naruszeń): Catalog ↔ Activity, czystość Markup, Contracts bez referencji projektów,
czystość domeny obu kontekstów, API obu kontekstów zależne tylko od aplikacji.

## Catalog_application_does_not_depend_on_infrastructure_or_api — enabled in R2 (35)

- `Materials.Catalog.Application.CatalogModule -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Common.SqlErrors -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Contents.ContentService -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Courses.CourseDeletionService -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Courses.CoursePublishGuards -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Courses.CourseService -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Courses.CourseVersionService -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Courses.CourseWorkflowSubject -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Dictionaries.DictionaryKeys -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Dictionaries.DictionaryService -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Dictionaries.PersonService -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Dictionaries.TagService -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Dictionaries.TermService -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Reading.ContentReadService -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Reading.CourseReadService -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Reading.ReaderLanguages -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Reading.ReaderListing -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Reading.ReaderTags -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Reading.ReferenceQueryService -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Reading.SearchSourceService -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Reading.SyncService -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Reading.Visibility -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Search.SearchModule -> Materials.Catalog.Infrastructure.Search.MeilisearchOptions, Materials.Catalog.Infrastructure.Search.SearchServiceCollectionExtensions`
- `Materials.Catalog.Application.Search.SearchRequestHandlers -> Materials.Catalog.Infrastructure.Search.Text.Words`
- `Materials.Catalog.Application.Versions.ContentVersionService -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Versions.DictionaryChecks -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Versions.DraftSave -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Versions.ReferenceChecks -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Versions.StaleCheck -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Workflow.ContentDeletionService -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Workflow.ContentWorkflowSubject -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Workflow.PublishGuards -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Workflow.WorkflowLogs -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Workflow.WorkflowQueries -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`
- `Materials.Catalog.Application.Workflow.WorkflowService -> Materials.Catalog.Infrastructure.Persistence.CatalogDbContext`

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
