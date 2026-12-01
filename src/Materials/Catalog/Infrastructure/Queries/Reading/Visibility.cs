using System.Linq.Expressions;
using Materials.Catalog.Application.Features.Reading;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Queries.Reading;

/// <summary>
/// Jedyna definicja widoczności dla czytelnika. Materiał (kurs) jest widoczny dla (experience, język), gdy nie jest
/// usunięty i ma w tym języku wersję <c>published</c> przypisaną do tego experience; wszystko, co czytelnik dostaje,
/// pochodzi z tej wersji (indeks unikalny pozwala na najwyżej jedną opublikowaną wersję na język). Każde zapytanie
/// czytelnika zaczyna się od <see cref="VisibleContentVersions"/> albo <see cref="VisibleCourseVersions"/>.
/// </summary>
internal static class Visibility
{
    public static Expression<Func<ContentVersion, bool>> Content(string experience, string language)
        => v => v.State == VersionState.Published
                && v.Language == language
                && !v.Content.IsDeleted
                && v.Experiences.Any(e => e.ExperienceCode == experience);

    /// <summary>
    /// Wersja, z której materiał trafia do wyszukiwania w danym języku: opublikowana, materiał nieusunięty. To ta sama
    /// reguła co <see cref="Content"/> bez experience — experience jest filtrem indeksu, a wynik wyszukiwania i tak
    /// przechodzi przez <see cref="Content"/>.
    /// </summary>
    public static Expression<Func<ContentVersion, bool>> Indexable(string language)
        => v => v.State == VersionState.Published
                && v.Language == language
                && !v.Content.IsDeleted;

    public static Expression<Func<CourseVersion, bool>> Course(string experience, string language)
        => v => v.State == VersionState.Published
                && v.Language == language
                && !v.Course.IsDeleted
                && v.Experiences.Any(e => e.ExperienceCode == experience);

    /// <summary>
    /// Wersja, przez którą materiał mógł być kiedyś widoczny dla (experience, język): w tym języku, przypisana do
    /// experience i kiedyś opublikowana. Podstawa listy <c>removed</c> w synchronizacji (bez względu na usunięcie materiału).
    /// </summary>
    public static Expression<Func<ContentVersion, bool>> OnceVisible(string experience, string language)
        => v => v.Language == language
                && v.PublishedAt != null
                && v.Experiences.Any(e => e.ExperienceCode == experience);

    public static IQueryable<ContentVersion> VisibleContentVersions(this CatalogDbContext db, ReaderContext reader)
        => db.ContentVersions.AsNoTracking().Where(Content(reader.Experience, reader.Language));

    public static IQueryable<CourseVersion> VisibleCourseVersions(this CatalogDbContext db, ReaderContext reader)
        => db.CourseVersions.AsNoTracking().Where(Course(reader.Experience, reader.Language));

    /// <summary>Identyfikatory materiałów widocznych dla czytelnika (podzapytanie, np. do filtrowania lekcji).</summary>
    public static IQueryable<Guid> VisibleContentIds(this CatalogDbContext db, ReaderContext reader)
        => db.VisibleContentVersions(reader).Select(v => v.ContentId);
}
