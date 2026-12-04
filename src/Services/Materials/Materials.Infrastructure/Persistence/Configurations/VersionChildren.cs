using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Configurations;

internal static class VersionChildren
{
    public const string Id = "Id";
    public const string VersionId = "VersionId";

    public static void Map<T, TVersionId>(EntityTypeBuilder<T> builder, string table, string primaryKey, string idColumn, string versionIdColumn)
        where T : class
        where TVersionId : struct
    {
        builder.ToTable(table);
        builder.Property<Guid>(Id).HasColumnName(idColumn);
        builder.HasKey(Id).HasName(primaryKey);
        builder.Property<TVersionId>(VersionId).HasColumnName(versionIdColumn);
    }
}
