using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.CourseVersions;
using Materials.Catalog.Domain.Experiences;
using Materials.Catalog.Domain.Languages;
using Materials.Catalog.Domain.Persons;
using Materials.Catalog.Domain.Tags;
using Materials.Catalog.Domain.Terms;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

/// <summary>Konwertery identyfikatorów i obiektów wartości modelu zapisu na kolumny bez zmian (<c>uniqueidentifier</c>, tekst, liczba).</summary>
internal static class IdConversions
{
    public static readonly ValueConverter<ContentId, Guid> ContentId = new(id => id.Value, value => Domain.Contents.ContentId.From(value));

    public static readonly ValueConverter<ContentVersionId, Guid> ContentVersionId = new(id => id.Value, value => Domain.ContentVersions.ContentVersionId.From(value));

    public static readonly ValueConverter<CourseId, Guid> CourseId = new(id => id.Value, value => Domain.Courses.CourseId.From(value));

    public static readonly ValueConverter<CourseVersionId, Guid> CourseVersionId = new(id => id.Value, value => Domain.CourseVersions.CourseVersionId.From(value));

    public static readonly ValueConverter<CourseModuleId, Guid> CourseModuleId = new(id => id.Value, value => Domain.CourseVersions.CourseModuleId.From(value));

    public static readonly ValueConverter<LessonId, Guid> LessonId = new(id => id.Value, value => Domain.CourseVersions.LessonId.From(value));

    public static readonly ValueConverter<Slug, string> Slug = new(slug => slug.Value, value => Domain.Common.Slug.FromTrusted(value));

    public static readonly ValueConverter<LanguageCode, string> Language = new(code => code.Value, value => LanguageCode.FromTrusted(value));

    public static readonly ValueConverter<VersionNo, int> VersionNo = new(no => no.Value, value => Domain.Common.VersionNo.FromTrusted(value));

    public static readonly ValueConverter<TagId, Guid> TagId = new(id => id.Value, value => Domain.Tags.TagId.From(value));

    public static readonly ValueConverter<PersonId, Guid> PersonId = new(id => id.Value, value => Domain.Persons.PersonId.From(value));

    public static readonly ValueConverter<TermId, Guid> TermId = new(id => id.Value, value => Domain.Terms.TermId.From(value));

    public static readonly ValueConverter<ExperienceId, Guid> ExperienceId = new(id => id.Value, value => Domain.Experiences.ExperienceId.From(value));

    public static readonly ValueConverter<LanguageId, Guid> LanguageId = new(id => id.Value, value => Domain.Languages.LanguageId.From(value));

    public static readonly ValueConverter<DictionaryCode, string> DictionaryCode = new(code => code.Value, value => Domain.Common.DictionaryCode.FromTrusted(value));

    public static readonly ValueConverter<Collation, string> Collation = new(collation => collation.Value, value => Domain.Languages.Collation.FromTrusted(value));
}
