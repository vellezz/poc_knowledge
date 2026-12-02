using Materials.Application.Features.Reading;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>
/// Jedyna definicja widoczności dla czytelnika. Materiał (kurs) jest widoczny dla (experience, język), gdy nie jest
/// usunięty i ma w tym języku wersję <c>published</c> przypisaną do tego experience; wszystko, co czytelnik dostaje,
/// pochodzi z tej wersji (indeks unikalny pozwala na najwyżej jedną opublikowaną wersję na język). Każde zapytanie
/// czytelnika zaczyna się od <see cref="VisibleContentVersions"/> albo <see cref="VisibleCourseVersions"/>.
/// Usunięcie odrzuca złączenie z materiałem (kursem): filtr miękkiego usunięcia działa na jego zbiorze.
/// </summary>
internal static class Visibility
{
    public static IQueryable<ContentVersionRow> VisibleContentVersions(this MaterialsReadDbContext db, ReaderContext reader)
        => from v in db.IndexableContentVersions(reader.Language)
           where db.ContentVersionExperiences.Any(e => e.VersionId == v.Id && e.ExperienceCode == reader.Experience)
           select v;

    /// <summary>
    /// Wersje, z których materiały trafiają do wyszukiwania w danym języku: opublikowane, materiał nieusunięty. To ta sama
    /// reguła co <see cref="VisibleContentVersions"/> bez experience — experience jest filtrem indeksu, a wynik wyszukiwania
    /// i tak przechodzi przez <see cref="VisibleContentVersions"/>.
    /// </summary>
    public static IQueryable<ContentVersionRow> IndexableContentVersions(this MaterialsReadDbContext db, string language)
        => from v in db.ContentVersions
           join c in db.Contents on v.ContentId equals c.Id
           where v.State == VersionState.Published && v.Language == language
           select v;

    public static IQueryable<CourseVersionRow> VisibleCourseVersions(this MaterialsReadDbContext db, ReaderContext reader)
        => from v in db.CourseVersions
           join c in db.Courses on v.CourseId equals c.Id
           where v.State == VersionState.Published
                 && v.Language == reader.Language
                 && db.CourseVersionExperiences.Any(e => e.VersionId == v.Id && e.ExperienceCode == reader.Experience)
           select v;

    /// <summary>
    /// Wersje, przez które materiał mógł być kiedyś widoczny dla (experience, język): w tym języku, przypisane do
    /// experience i kiedyś opublikowane. Podstawa listy <c>removed</c> w synchronizacji (bez względu na usunięcie materiału).
    /// </summary>
    public static IQueryable<ContentVersionRow> OnceVisibleContentVersions(this MaterialsReadDbContext db, ReaderContext reader)
        => from v in db.ContentVersions
           where v.Language == reader.Language
                 && v.PublishedAt != null
                 && db.ContentVersionExperiences.Any(e => e.VersionId == v.Id && e.ExperienceCode == reader.Experience)
           select v;

    /// <summary>Identyfikatory materiałów widocznych dla czytelnika (podzapytanie, np. do filtrowania lekcji).</summary>
    public static IQueryable<Guid> VisibleContentIds(this MaterialsReadDbContext db, ReaderContext reader)
        => db.VisibleContentVersions(reader).Select(v => v.ContentId);
}
