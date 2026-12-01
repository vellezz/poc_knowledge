using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.Courses;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

/// <summary>Konwertery identyfikatorów i obiektów wartości modelu zapisu na kolumny bez zmian (<c>uniqueidentifier</c>, tekst, liczba).</summary>
internal static class IdConversions
{
    public static readonly ValueConverter<ContentId, Guid> ContentId = new(id => id.Value, value => Domain.Contents.ContentId.From(value));

    public static readonly ValueConverter<ContentVersionId, Guid> ContentVersionId = new(id => id.Value, value => Domain.Contents.ContentVersionId.From(value));

    public static readonly ValueConverter<CourseId, Guid> CourseId = new(id => id.Value, value => Domain.Courses.CourseId.From(value));

    public static readonly ValueConverter<CourseVersionId, Guid> CourseVersionId = new(id => id.Value, value => Domain.Courses.CourseVersionId.From(value));

    public static readonly ValueConverter<CourseModuleId, Guid> CourseModuleId = new(id => id.Value, value => Domain.Courses.CourseModuleId.From(value));

    public static readonly ValueConverter<LessonId, Guid> LessonId = new(id => id.Value, value => Domain.Courses.LessonId.From(value));

    public static readonly ValueConverter<Slug, string> Slug = new(slug => slug.Value, value => Domain.Common.Slug.FromTrusted(value));

    public static readonly ValueConverter<LanguageCode, string> Language = new(code => code.Value, value => LanguageCode.FromTrusted(value));

    public static readonly ValueConverter<VersionNo, int> VersionNo = new(no => no.Value, value => Domain.Common.VersionNo.FromTrusted(value));
}
