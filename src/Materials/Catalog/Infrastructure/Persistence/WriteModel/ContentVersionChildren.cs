using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

/// <summary>
/// Wspólne mapowanie wierszy podrzędnych wersji materiału: klucz techniczny i klucz obcy wersji są właściwościami
/// cieniowymi (domena ich nie widzi), wiersze są zastępowane przy zapisie szkicu.
/// </summary>
internal static class ContentVersionChildren
{
    public const string Id = "Id";
    public const string VersionId = "VersionId";

    public static void Map<T>(EntityTypeBuilder<T> builder, string table, string primaryKey, string idColumn)
        where T : class
    {
        builder.ToTable(table, "catalog");
        builder.Property<Guid>(Id).HasColumnName(idColumn);
        builder.HasKey(Id).HasName(primaryKey);
        builder.Property<ContentVersionId>(VersionId).HasColumnName("covex_id").HasConversion(IdConversions.ContentVersionId);
    }
}
