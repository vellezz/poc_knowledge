using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.CourseVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

/// <summary>Klucz obcy wersji kursu w wierszach podrzędnych: właściwość cieniowa (domena go nie widzi).</summary>
internal static class CourseVersionChildren
{
    public const string Id = "Id";
    public const string VersionId = "VersionId";

    public static void Map<T>(EntityTypeBuilder<T> builder, string table, string primaryKey, string idColumn)
        where T : class
    {
        builder.ToTable(table, "catalog");
        builder.Property<Guid>(Id).HasColumnName(idColumn);
        builder.HasKey(Id).HasName(primaryKey);
        MapVersionId(builder);
    }

    public static void MapVersionId<T>(EntityTypeBuilder<T> builder)
        where T : class
        => builder.Property<CourseVersionId>(VersionId).HasColumnName("cuvex_id").HasConversion(IdConversions.CourseVersionId);
}
