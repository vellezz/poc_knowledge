using Materials.Catalog.Common;
using Materials.Catalog.Entities;
using Materials.Catalog.Versions;
using Materials.Shared.Results;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Courses;

/// <summary>Zapis wersji kursu: utworzenie szkicu (pustego, kopii albo tłumaczenia) i zapis szkicu z modułami i lekcjami.</summary>
public sealed class CourseVersionService(CatalogDbContext db, TimeProvider clock)
{
    private const string VersionNoIndex = "UQ_cuvex_courx_id_cuvex_language_cuvex_version_no";

    /// <summary>
    /// Zapis szkicu w jednej transakcji: walidacja pól, sprawdzenie wskazanych kodów i materiałów, potem zajęcie
    /// wiersza wersji (po <c>rowVersion</c> klienta), dotknięcie żywego kursu i zastąpienie pól oraz kolekcji.
    /// Przy błędach nic się nie zmienia. Szkic może nie mieć modułów ani lekcji — to sprawdza dopiero publikacja.
    /// </summary>
    public async Task<Result<CourseSaveResult>> SaveAsync(
        Guid versionId, byte[] rowVersion, SaveCourseVersionCommand cmd, string userId, CancellationToken ct)
    {
        var version = await LoadWithCollections(db.CourseVersions)
            .SingleOrDefaultAsync(v => v.Id == versionId && !v.Course.IsDeleted, ct);
        if (version is null)
        {
            return Failure.NotFound($"Wersja {versionId} nie istnieje.");
        }

        if (version.State != VersionState.Draft)
        {
            return Failure.Conflict(CatalogErrors.VersionNotEditable, "Edytować można tylko szkic.");
        }

        if (!version.RowVersion.AsSpan().SequenceEqual(rowVersion))
        {
            return ConcurrencyConflict();
        }

        var errors = new List<ValidationError>();
        var data = CourseCommandValidator.Validate(cmd, errors);
        if (errors.Any(e => e.Code == CatalogErrors.TooLarge))
        {
            return Failure.Validation(errors);
        }

        await DictionaryChecks.ExperiencesAndTagsAsync(db, version.Language, cmd.Experiences, cmd.Tags, errors, ct);
        await CheckLessonsExistAsync(cmd.Modules ?? [], errors, ct);
        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // Zajęcie wiersza wersji warunkowo na rowVersion klienta, zanim ruszą wiersze podrzędne: równoległy zapis
            // z tym samym If-Match czeka na blokadę, a po zatwierdzeniu tego nie znajduje już swojego rowVersion (0 wierszy).
            var claimed = await db.CourseVersions
                .Where(v => v.Id == versionId && v.RowVersion == rowVersion && v.State == VersionState.Draft)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.Title, v => v.Title), ct);
            if (claimed == 0)
            {
                return ConcurrencyConflict();
            }

            // Kurs usunięty po wczytaniu wersji: zapis nie może się przemknąć (dotknięcie żywego wiersza kursu).
            if (!await TouchCourseAsync(version.CourseId, clock.GetUtcNow(), ct))
            {
                return Failure.NotFound($"Wersja {versionId} nie istnieje.");
            }

            var claimedRowVersion = await db.CourseVersions.Where(v => v.Id == versionId).Select(v => v.RowVersion).SingleAsync(ct);

            CourseVersionWriter.Apply(version, data);

            // Wiersz wersji zawsze trafia do UPDATE (także gdy zmieniły się tylko kolekcje), więc rowVersion zwrócony
            // klientowi jest końcowy dla całego zapisu.
            db.Entry(version).Property(v => v.RowVersion).OriginalValue = claimedRowVersion;
            db.Entry(version).Property(v => v.Title).IsModified = true;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ConcurrencyConflict();
        }
        catch (DbUpdateException exception) when (SqlErrors.IsUniqueViolation(exception) || SqlErrors.IsDeadlock(exception))
        {
            return ConcurrencyConflict();
        }

        var isStale = await StaleCheck.IsCourseStaleAsync(db, version.CourseId, version.SourceVersionId, ct);
        return new CourseSaveResult(version.RowVersion, isStale);
    }

    /// <summary>
    /// Nowy szkic w linii języka: <c>VersionNo</c> o jeden większy od najwyższego w tym języku. Z wersji źródłowej
    /// w tym samym języku powstaje kopia, w innym — tłumaczenie (<c>SourceVersionId</c>). Kody słownikowe kopii
    /// nie są sprawdzane: tłumacz poprawia je przed zapisem, który waliduje. Lekcje kopii dostają nowe <c>Id</c>.
    /// </summary>
    public async Task<Result<CourseVersionCreated>> CreateAsync(Guid courseId, string? language, Guid? fromVersionId, string userId, CancellationToken ct)
    {
        if (!await db.Courses.AnyAsync(c => c.Id == courseId && !c.IsDeleted, ct))
        {
            return Failure.NotFound($"Kurs {courseId} nie istnieje.");
        }

        var languageCode = string.IsNullOrWhiteSpace(language)
            ? null
            : await db.Languages.Where(l => l.Code == language).Select(l => l.Code).SingleOrDefaultAsync(ct);
        if (languageCode is null)
        {
            return Failure.Validation(ValidationError.ForField("language", CatalogErrors.UnknownLanguage, $"Język '{language}' nie istnieje w słowniku."));
        }

        CourseVersion? source = null;
        if (fromVersionId is { } sourceId)
        {
            source = await LoadWithCollections(db.CourseVersions.AsNoTracking())
                .SingleOrDefaultAsync(v => v.Id == sourceId && v.CourseId == courseId, ct);
            if (source is null)
            {
                return Failure.Validation(ValidationError.ForField("fromVersionId", CatalogErrors.UnknownVersion, $"Wersja {sourceId} nie należy do tego kursu."));
            }
        }

        var line = db.CourseVersions.Where(v => v.CourseId == courseId && v.Language == languageCode);
        if (await line.AnyAsync(v => v.State == VersionState.Draft || v.State == VersionState.InReview || v.State == VersionState.Approved, ct))
        {
            return OpenVersionExists(languageCode);
        }

        var now = clock.GetUtcNow();
        var version = new CourseVersion
        {
            Id = Guid.CreateVersion7(),
            CourseId = courseId,
            Language = languageCode,
            VersionNo = (await line.MaxAsync(v => (int?)v.VersionNo, ct) ?? 0) + 1,
            State = VersionState.Draft,
        };
        if (source is not null)
        {
            Copy(source, version);
        }

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // Kurs usunięty po odczycie: nowa wersja nie może się przemknąć (dotknięcie żywego wiersza kursu).
            if (!await TouchCourseAsync(courseId, now, ct))
            {
                return Failure.NotFound($"Kurs {courseId} nie istnieje.");
            }

            db.CourseVersions.Add(version);
            db.WorkflowLogs.Add(new WorkflowLog
            {
                Id = Guid.CreateVersion7(), VersionId = version.Id, SubjectKind = SubjectKind.Course,
                FromState = null, ToState = VersionState.Draft, UserId = userId, At = now,
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException exception) when (SqlErrors.IsUniqueViolation(exception, VersionNoIndex))
        {
            // Równoległe utworzenie wersji w tym samym języku zajęło numer (indeks unikalny).
            return OpenVersionExists(languageCode);
        }

        return new CourseVersionCreated(version.Id, version.VersionNo, version.RowVersion);
    }

    /// <summary>Wersja ze wszystkimi polami, modułami i lekcjami; wersje usuniętych kursów są niewidoczne.</summary>
    public async Task<Result<CourseVersionDetail>> GetAsync(Guid versionId, CancellationToken ct)
    {
        var version = await LoadWithCollections(db.CourseVersions.AsNoTracking())
            .SingleOrDefaultAsync(v => v.Id == versionId && !v.Course.IsDeleted, ct);
        if (version is null)
        {
            return Failure.NotFound($"Wersja {versionId} nie istnieje.");
        }

        var isStale = await StaleCheck.IsCourseStaleAsync(db, version.CourseId, version.SourceVersionId, ct);
        return CourseVersionDetail.From(version, isStale);
    }

    /// <summary>Lekcje muszą wskazywać istniejące, nieusunięte materiały; błąd niesie ścieżkę pozycji w komendzie.</summary>
    private async Task CheckLessonsExistAsync(IReadOnlyList<CourseModuleItem> modules, List<ValidationError> errors, CancellationToken ct)
    {
        var ids = modules.Where(m => m?.Lessons is not null).SelectMany(m => m.Lessons).Distinct().ToList();
        var existing = ids.Count == 0
            ? []
            : (await db.Contents.AsNoTracking().Where(c => ids.Contains(c.Id)).Select(c => c.Id).ToListAsync(ct)).ToHashSet();
        for (var i = 0; i < modules.Count; i++)
        {
            var lessons = modules[i]?.Lessons ?? [];
            for (var j = 0; j < lessons.Count; j++)
            {
                if (!existing.Contains(lessons[j]))
                {
                    errors.Add(ValidationError.ForField($"modules[{i}].lessons[{j}]", CatalogErrors.UnknownContent,
                        $"Materiał {lessons[j]} nie istnieje."));
                }
            }
        }
    }

    /// <summary>Dotyka żywego wiersza kursu (<c>UpdatedAt</c>); <c>false</c>, gdy kurs jest usunięty albo nie istnieje.</summary>
    private async Task<bool> TouchCourseAsync(Guid courseId, DateTimeOffset now, CancellationToken ct)
        => await db.Courses.Where(c => c.Id == courseId && !c.IsDeleted)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UpdatedAt, now), ct) > 0;

    /// <summary>Kopia pól i kolekcji; kopia w tym samym języku pozostaje tłumaczeniem tego samego źródła, w innym — źródłem jest kopiowana wersja.</summary>
    private static void Copy(CourseVersion source, CourseVersion target)
    {
        target.SourceVersionId = source.Language == target.Language ? source.SourceVersionId : source.Id;
        target.Title = source.Title;
        target.Summary = source.Summary;
        target.DurationSec = source.DurationSec;
        target.Level = source.Level;
        target.AgeBand = source.AgeBand;
        target.ReviewDueAt = source.ReviewDueAt;
        target.Experiences.AddRange(source.Experiences.Select(e => new CourseVersionExperience { ExperienceCode = e.ExperienceCode }));
        target.Tags.AddRange(source.Tags.Select(t => new CourseVersionTag { TagCode = t.TagCode }));
        target.Modules.AddRange(source.Modules.OrderBy(m => m.Order).Select(m => new CourseModule
        {
            Order = m.Order,
            Title = m.Title,
            Lessons = [.. m.Lessons.OrderBy(l => l.Order).Select(l => new Lesson { Order = l.Order, ContentId = l.ContentId })],
        }));
    }

    private static IQueryable<CourseVersion> LoadWithCollections(IQueryable<CourseVersion> query)
        => query
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.Modules).ThenInclude(m => m.Lessons)
            .AsSplitQuery();

    private static Failure OpenVersionExists(string language)
        => Failure.Conflict(CatalogErrors.OpenVersionExists, $"Kurs ma już otwartą wersję w języku '{language}'.");

    private static Failure ConcurrencyConflict()
        => Failure.Conflict(CatalogErrors.ConcurrencyConflict, "Wersję zmienił w międzyczasie ktoś inny. Odśwież ją i zapisz ponownie.");
}
