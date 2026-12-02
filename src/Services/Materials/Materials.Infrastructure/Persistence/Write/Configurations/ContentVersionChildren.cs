using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal static class ContentVersionChildren
{
    public const string Id = "Id";
    public const string VersionId = "VersionId";

    public static void Map<T>(EntityTypeBuilder<T> builder, string table, string primaryKey, string idColumn)
        where T : class
    {
        builder.ToTable(table, "materials");
        builder.Property<Guid>(Id).HasColumnName(idColumn);
        builder.HasKey(Id).HasName(primaryKey);
        builder.Property<ContentVersionId>(VersionId).HasColumnName("covex_id").HasConversion(IdConversions.ContentVersionId);
    }
}
