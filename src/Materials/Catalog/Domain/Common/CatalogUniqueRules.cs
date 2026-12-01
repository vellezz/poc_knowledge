using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.Common;

/// <summary>Reguły unikalności katalogu rozstrzygane ostatecznie przez indeksy unikalne (wyścig równoległych zapisów).</summary>
public static class CatalogUniqueRules
{
    /// <summary>Slug materiału, także wśród usuniętych.</summary>
    public static readonly UniqueRule ContentSlug = new("content.slug");

    /// <summary>Slug kursu, także wśród usuniętych.</summary>
    public static readonly UniqueRule CourseSlug = new("course.slug");

    /// <summary>Numer wersji materiału w linii języka.</summary>
    public static readonly UniqueRule ContentVersionNo = new("content_version.version_no");

    /// <summary>Numer wersji kursu w linii języka.</summary>
    public static readonly UniqueRule CourseVersionNo = new("course_version.version_no");
}
