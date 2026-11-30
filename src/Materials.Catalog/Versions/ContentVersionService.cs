using Materials.Catalog.Common;
using Materials.Catalog.Entities;
using Materials.Markup;
using Materials.Shared.Results;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Versions;

/// <summary>Zapis wersji materiału: utworzenie szkicu (pustego, kopii albo tłumaczenia) i zapis szkicu przez potok treści.</summary>
public sealed class ContentVersionService(CatalogDbContext db, TimeProvider clock)
{
    private const string VersionNoIndex = "UQ_covex_contx_id_covex_language_covex_version_no";

    /// <summary>
    /// Zapis szkicu w jednej transakcji: walidacja pól, przetworzenie treści, sprawdzenie wskazanych kodów,
    /// potem zastąpienie pól, treści i kolekcji podrzędnych oraz przeliczenie spisów. Przy błędach nic się nie zmienia.
    /// <paramref name="userId"/> nie jest dziś zapisywany: zapis szkicu nie jest zmianą stanu, więc nie trafia do dziennika obiegu.
    /// </summary>
    public async Task<Result<SaveResult>> SaveAsync(Guid versionId, byte[] rowVersion, SaveVersionCommand cmd, string userId, CancellationToken ct)
    {
        var version = await LoadWithCollections(db.ContentVersions.Include(v => v.Content))
            .SingleOrDefaultAsync(v => v.Id == versionId, ct);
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
        var data = VersionCommandValidator.Validate(cmd, errors);
        if (errors.Any(e => e.Code == CatalogErrors.TooLarge))
        {
            // Za duże listy: bez przetwarzania treści i zapytań o kody.
            return Failure.Validation(errors);
        }

        var markup = MarkupProcessor.Process(cmd.BodyMarkdown ?? string.Empty);
        errors.AddRange(markup.Errors.Select(e => ValidationError.ForLine(e.Line, e.Code, e.Message)));
        await new ReferenceChecks(db).CheckAsync(version.Language, cmd, markup, data, errors, ct);
        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // Zajęcie wiersza wersji warunkowo na rowVersion klienta, zanim ruszą wiersze podrzędne: równoległy zapis
            // z tym samym If-Match czeka na blokadę, a po zatwierdzeniu tego nie znajduje już swojego rowVersion (0 wierszy).
            var claimed = await db.ContentVersions
                .Where(v => v.Id == versionId && v.RowVersion == rowVersion && v.State == VersionState.Draft)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.Title, v => v.Title), ct);
            if (claimed == 0)
            {
                return ConcurrencyConflict();
            }

            // Materiał usunięty po wczytaniu wersji: zapis nie może się przemknąć (dotknięcie żywego wiersza materiału).
            if (!await TouchContentAsync(version.ContentId, clock.GetUtcNow(), ct))
            {
                return Failure.NotFound($"Wersja {versionId} nie istnieje.");
            }

            var claimedRowVersion = await db.ContentVersions.Where(v => v.Id == versionId).Select(v => v.RowVersion).SingleAsync(ct);

            VersionWriter.Apply(version, data, markup);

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

        var isStale = await StaleCheck.IsStaleAsync(db, version.ContentId, version.SourceVersionId, ct);
        return new SaveResult(version.RowVersion, version.BodyMarkdown, isStale);
    }

    /// <summary>
    /// Nowy szkic w linii języka: <c>VersionNo</c> o jeden większy od najwyższego w tym języku. Z wersji źródłowej
    /// w tym samym języku powstaje kopia, w innym — tłumaczenie (<c>SourceVersionId</c>). Kody słownikowe kopii
    /// nie są sprawdzane: tłumacz poprawia je przed zapisem, który waliduje.
    /// </summary>
    public async Task<Result<VersionCreated>> CreateAsync(Guid contentId, string? language, Guid? fromVersionId, string userId, CancellationToken ct)
    {
        if (!await db.Contents.AnyAsync(c => c.Id == contentId, ct))
        {
            return Failure.NotFound($"Materiał {contentId} nie istnieje.");
        }

        var languageCode = string.IsNullOrWhiteSpace(language)
            ? null
            : await db.Languages.Where(l => l.Code == language).Select(l => l.Code).SingleOrDefaultAsync(ct);
        if (languageCode is null)
        {
            return Failure.Validation(ValidationError.ForField("language", CatalogErrors.UnknownLanguage, $"Język '{language}' nie istnieje w słowniku."));
        }

        ContentVersion? source = null;
        if (fromVersionId is { } sourceId)
        {
            source = await LoadWithCollections(db.ContentVersions.AsNoTracking())
                .SingleOrDefaultAsync(v => v.Id == sourceId && v.ContentId == contentId, ct);
            if (source is null)
            {
                return Failure.Validation(ValidationError.ForField("fromVersionId", CatalogErrors.UnknownVersion, $"Wersja {sourceId} nie należy do tego materiału."));
            }
        }

        var line = db.ContentVersions.Where(v => v.ContentId == contentId && v.Language == languageCode);
        if (await line.AnyAsync(v => v.State == VersionState.Draft || v.State == VersionState.InReview || v.State == VersionState.Approved, ct))
        {
            return Failure.Conflict(CatalogErrors.OpenVersionExists, $"Materiał ma już otwartą wersję w języku '{languageCode}'.");
        }

        var now = clock.GetUtcNow();
        var version = new ContentVersion
        {
            Id = Guid.CreateVersion7(),
            ContentId = contentId,
            Language = languageCode,
            VersionNo = (await line.MaxAsync(v => (int?)v.VersionNo, ct) ?? 0) + 1,
            State = VersionState.Draft,
        };
        Fill(version, source, languageCode);

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // Materiał usunięty po odczycie: nowa wersja nie może się przemknąć (dotknięcie żywego wiersza materiału).
            if (!await TouchContentAsync(contentId, now, ct))
            {
                return Failure.NotFound($"Materiał {contentId} nie istnieje.");
            }

            db.ContentVersions.Add(version);
            db.WorkflowLogs.Add(new WorkflowLog
            {
                Id = Guid.CreateVersion7(), VersionId = version.Id, SubjectKind = SubjectKind.Content,
                FromState = null, ToState = VersionState.Draft, UserId = userId, At = now,
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException exception) when (SqlErrors.IsUniqueViolation(exception, VersionNoIndex))
        {
            // Równoległe utworzenie wersji w tym samym języku zajęło numer (indeks unikalny).
            return Failure.Conflict(CatalogErrors.OpenVersionExists, $"Materiał ma już otwartą wersję w języku '{languageCode}'.");
        }

        return new VersionCreated(version.Id, version.VersionNo, version.RowVersion);
    }

    /// <summary>Wersja ze wszystkimi polami i kolekcjami; wersje usuniętych materiałów są niewidoczne.</summary>
    public async Task<Result<VersionDetail>> GetAsync(Guid versionId, CancellationToken ct)
    {
        var version = await LoadWithCollections(db.ContentVersions.AsNoTracking().Where(v => !v.Content.IsDeleted))
            .SingleOrDefaultAsync(v => v.Id == versionId, ct);
        if (version is null)
        {
            return Failure.NotFound($"Wersja {versionId} nie istnieje.");
        }

        var isStale = await StaleCheck.IsStaleAsync(db, version.ContentId, version.SourceVersionId, ct);
        return VersionDetail.From(version, isStale);
    }

    /// <summary>Dotyka żywego wiersza materiału (<c>UpdatedAt</c>); <c>false</c>, gdy materiał jest usunięty albo nie istnieje.</summary>
    private async Task<bool> TouchContentAsync(Guid contentId, DateTimeOffset now, CancellationToken ct)
        => await db.Contents.Where(c => c.Id == contentId && !c.IsDeleted)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UpdatedAt, now), ct) > 0;

    private static void Fill(ContentVersion version, ContentVersion? source, string language)
    {
        if (source is null)
        {
            VersionWriter.Apply(version, VersionData.Empty, MarkupProcessor.Process(string.Empty));
            return;
        }

        // Kopia w tym samym języku pozostaje tłumaczeniem tego samego źródła; w innym języku źródłem jest kopiowana wersja.
        version.SourceVersionId = source.Language == language ? source.SourceVersionId : source.Id;
        var data = VersionData.CopyOf(source);
        var markup = MarkupProcessor.Process(source.BodyMarkdown);
        if (markup.IsValid)
        {
            VersionWriter.Apply(version, data, markup);
        }
        else
        {
            VersionWriter.ApplyVerbatim(version, data, source);
        }
    }

    private static IQueryable<ContentVersion> LoadWithCollections(IQueryable<ContentVersion> query)
        => query
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.People).Include(v => v.Sources)
            .Include(v => v.FollowUps).Include(v => v.References).Include(v => v.Media)
            .AsSplitQuery();

    private static Failure ConcurrencyConflict()
        => Failure.Conflict(CatalogErrors.ConcurrencyConflict, "Wersję zmienił w międzyczasie ktoś inny. Odśwież ją i zapisz ponownie.");
}
